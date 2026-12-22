using System;
using System.Collections.Generic;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>比べ方（data-model §3 の ComparisonState.Mode）。</summary>
    public enum CompareMode
    {
        /// <summary>並べる（同じ解析の画面を左右に 2 つ）。</summary>
        SideBySide,

        /// <summary>重ねる（1 つのグラフに 2 つのデータ）。</summary>
        Overlay,
    }

    /// <summary>
    /// 比べる組み合わせ（T082、T149。data-model §3、FR-032〜FR-034b、ADR-008、ADR-018）。
    /// 主（このタブの解析）と相手（同じ解析のほかのタブの解析そのもの）を比べる。相手は作らない。
    /// 比べている間は、相手も主の <see cref="ScaleState"/> を使い（FR-033）、やめたら相手は比べる前の目盛に戻る。
    /// 解析の設定は主と相手で別に持つ（FR-034）。「重ねる」のグラフは解析の ViewModel が作る（ADR-008）。
    /// 横軸のずらし量（FR-034a）は表示だけを変え、計算の結果は変えない。
    /// </summary>
    public sealed class ComparisonState : ObservableObject, IDisposable
    {
        private readonly ScaleState _secondaryOwnScale;
        private readonly string? _secondaryOwnMaximizedChart;
        private CompareMode _mode;
        private bool _canOverlay = true;
        private string _overlayUnavailableReason = string.Empty;
        private string _notice = string.Empty;
        private bool _isRightShown;
        private string _primaryOffsetText = "0";
        private string _secondaryOffsetText = "0";
        private double _primaryOffset;
        private double _secondaryOffset;
        private bool _hasOffsetError;
        private bool _disposed;

        public ComparisonState(AnalysisViewModelBase primary, AnalysisViewModelBase secondary)
        {
            Primary = primary ?? throw new ArgumentNullException(nameof(primary));
            Secondary = secondary ?? throw new ArgumentNullException(nameof(secondary));
            if (primary.GetType() != secondary.GetType())
            {
                throw new ArgumentException("比べるのは同じ解析どうし。", nameof(secondary));
            }

            if (ReferenceEquals(primary, secondary))
            {
                throw new ArgumentException("自分とは比べない。", nameof(secondary));
            }

            // 目盛は 1 つだけ（FR-033。そろえない設定はない）。相手の目盛は、やめたときに戻す
            _secondaryOwnScale = Secondary.Scale;
            Secondary.Scale = Primary.Scale;
            Secondary.CopyDisplayOptionsFrom(Primary);

            // 1 つだけ広く出すグラフも左右で同じにする（ADR-020）。相手の並びは、やめたときに戻す
            _secondaryOwnMaximizedChart = Secondary.MaximizedChart;
            Secondary.MaximizedChart = Primary.MaximizedChart;
            Primary.ComparePartner = Secondary;
            Secondary.ComparePartner = Primary;
            Overlay = new OverlayChartsViewModel(primary.GetType()) { Scale = Primary.Scale };

            // 主な使い方は重ねること。重ねられるなら重ねるで始め、重ねられなければ並べる（FR-032）
            bool can = Primary.CanOverlayWith(Secondary, out string reason);
            _canOverlay = can;
            _overlayUnavailableReason = can ? string.Empty : reason;
            _mode = can ? CompareMode.Overlay : CompareMode.SideBySide;

            Primary.PropertyChanged += OnPrimaryChanged;
            Secondary.PropertyChanged += OnSecondaryChanged;
            PrimaryOffsetUpCommand = new RelayCommand(() => StepPrimaryOffset(1));
            PrimaryOffsetDownCommand = new RelayCommand(() => StepPrimaryOffset(-1));
            SecondaryOffsetUpCommand = new RelayCommand(() => StepSecondaryOffset(1));
            SecondaryOffsetDownCommand = new RelayCommand(() => StepSecondaryOffset(-1));
            OnModeChanged();
        }

        /// <summary>左のずらし量の ▲（1 刻み増やす。MVP の確認 #18）。</summary>
        public IRelayCommand PrimaryOffsetUpCommand { get; }

        /// <summary>左のずらし量の ▼（1 刻み減らす）。</summary>
        public IRelayCommand PrimaryOffsetDownCommand { get; }

        /// <summary>右のずらし量の ▲。</summary>
        public IRelayCommand SecondaryOffsetUpCommand { get; }

        /// <summary>右のずらし量の ▼。</summary>
        public IRelayCommand SecondaryOffsetDownCommand { get; }

        /// <summary>相手のタブのデータが置き換えられた（比べるのをやめる。FR-032）。</summary>
        public event EventHandler? SecondaryDatasetReplaced;

        /// <summary>
        /// 相手のタブの、比べる前の自分の目盛（比べている間は主の目盛を使うので、相手のタブの目盛はここにある）。
        /// 状態のファイルには、相手のタブの目盛としてこれを書く（比べるのをやめたら戻る目盛。ADR-018）。
        /// </summary>
        public ScaleState SecondaryOwnScale => _secondaryOwnScale;

        /// <summary>主のタブの解析（左）。</summary>
        public AnalysisViewModelBase Primary { get; }

        /// <summary>相手のタブの解析（右）。相手のタブの解析そのもので、設定は主とは別に持つ。</summary>
        public AnalysisViewModelBase Secondary { get; }

        /// <summary>「重ねる」のグラフ（解析の画面のグラフの部品で描く）。</summary>
        public OverlayChartsViewModel Overlay { get; }

        /// <summary>比べ方。重ねられないときに「重ねる」にしようとしても、変えない。</summary>
        public CompareMode Mode
        {
            get => _mode;
            set
            {
                if (value == CompareMode.Overlay && !CanOverlay)
                {
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsOverlay));
                    return;
                }

                if (SetProperty(ref _mode, value))
                {
                    Notice = string.Empty;
                    OnModeChanged();
                }
            }
        }

        /// <summary>「並べる」か（画面の選択の部品に使う）。</summary>
        public bool IsSideBySide
        {
            get => _mode == CompareMode.SideBySide;
            set
            {
                if (value)
                {
                    Mode = CompareMode.SideBySide;
                }
            }
        }

        /// <summary>「重ねる」か（画面の選択の部品に使う）。</summary>
        public bool IsOverlay
        {
            get => _mode == CompareMode.Overlay;
            set
            {
                if (value)
                {
                    Mode = CompareMode.Overlay;
                }
            }
        }

        /// <summary>「重ねる」を選べるか（真円精度で計算に使った半径が違えば false。FR-032）。</summary>
        public bool CanOverlay
        {
            get => _canOverlay;
            private set => SetProperty(ref _canOverlay, value);
        }

        /// <summary>重ねられない理由（例: 半径が違う。2 つの半径を含む）。重ねられるときは空。</summary>
        public string OverlayUnavailableReason
        {
            get => _overlayUnavailableReason;
            private set => SetProperty(ref _overlayUnavailableReason, value);
        }

        /// <summary>知らせ（重ねている途中で重ねられなくなり、「並べる」に切り替えたとき。User Story 3 の受け入れ条件 6）。</summary>
        public string Notice
        {
            get => _notice;
            private set => SetProperty(ref _notice, value);
        }

        /// <summary>帯に左（主）のデータと解析の設定を出しているか（FR-034）。</summary>
        public bool IsLeftShown
        {
            get => !_isRightShown;
            set
            {
                if (value)
                {
                    IsRightShown = false;
                }
            }
        }

        /// <summary>帯に右（相手）のデータと解析の設定を出しているか（FR-034）。</summary>
        public bool IsRightShown
        {
            get => _isRightShown;
            set
            {
                if (SetProperty(ref _isRightShown, value))
                {
                    OnPropertyChanged(nameof(IsLeftShown));
                    OnPropertyChanged(nameof(BandViewModel));
                }
            }
        }

        /// <summary>帯に出す解析（左なら主、右なら相手）。</summary>
        public AnalysisViewModelBase BandViewModel => _isRightShown ? Secondary : Primary;

        /// <summary>左（主）の横軸のずらし量の入力欄（FR-034a）。空は 0。</summary>
        public string PrimaryOffsetText
        {
            get => _primaryOffsetText;
            set
            {
                if (SetProperty(ref _primaryOffsetText, value ?? string.Empty))
                {
                    ApplyOffsets();
                }
            }
        }

        /// <summary>右（相手）の横軸のずらし量の入力欄（FR-034a）。空は 0。</summary>
        public string SecondaryOffsetText
        {
            get => _secondaryOffsetText;
            set
            {
                if (SetProperty(ref _secondaryOffsetText, value ?? string.Empty))
                {
                    ApplyOffsets();
                }
            }
        }

        /// <summary>左（主）の横軸のずらし量（表示だけ）。</summary>
        public double PrimaryOffset
        {
            get => _primaryOffset;
            private set => SetProperty(ref _primaryOffset, value);
        }

        /// <summary>右（相手）の横軸のずらし量（表示だけ）。</summary>
        public double SecondaryOffset
        {
            get => _secondaryOffset;
            private set => SetProperty(ref _secondaryOffset, value);
        }

        /// <summary>ずらし量の入力欄に数値でない値がある（その欄は前の値のまま）。</summary>
        public bool HasOffsetError
        {
            get => _hasOffsetError;
            private set => SetProperty(ref _hasOffsetError, value);
        }

        /// <summary>ずらし量の入力欄の上のホイールの 1 段で動かす刻みの数（FR-034a、ADR-019。Shift を押しながらなら 1 刻み）。</summary>
        public const int WheelOffsetSteps = 10;

        /// <summary>
        /// 左（主）のずらし量の入力欄の上でホイールを <paramref name="notches"/> 段回した（上が正）。
        /// 1 段で 10 刻み、<paramref name="fine"/>（Shift）なら 1 刻み（FR-034a、ADR-019）。
        /// </summary>
        public void WheelPrimaryOffset(int notches, bool fine) => StepPrimaryOffset(notches * (fine ? 1 : WheelOffsetSteps));

        /// <summary>右（相手）のずらし量の入力欄の上でホイールを回した。</summary>
        public void WheelSecondaryOffset(int notches, bool fine) => StepSecondaryOffset(notches * (fine ? 1 : WheelOffsetSteps));

        /// <summary>
        /// 左（主）のずらし量を <paramref name="steps"/> 刻みだけ変える（▲▼ は 1 刻み、ホイールは <see cref="WheelPrimaryOffset"/>。MVP の確認 #18）。
        /// 1 刻みは、そのデータの 1 点ぶん（サーボ応答精度は制御周期、直線精度は 1 点）。数値の入力欄にも同じ値が出る。
        /// </summary>
        public void StepPrimaryOffset(int steps) => PrimaryOffsetText = Stepped(_primaryOffsetText, Primary.XOffsetStep, steps);

        /// <summary>右（相手）のずらし量を、マウスで <paramref name="steps"/> 刻みだけ変える。</summary>
        public void StepSecondaryOffset(int steps) => SecondaryOffsetText = Stepped(_secondaryOffsetText, Secondary.XOffsetStep, steps);

        private static string Stepped(string text, double step, int steps)
        {
            double current = TryParseOffset(text, out double v) ? v : 0;

            // 0.1 ms などの刻みで足していくと小数の誤差が出るので、丸めてから入力欄に出す
            double next = Math.Round(current + (step * steps), 9);
            return Text.FormatNumber(next);
        }

        /// <summary>この解析が横軸のずらし量を使うか（真円精度は使わない）。</summary>
        public bool SupportsXOffset => Primary.SupportsXOffset;

        /// <summary>ずらし量の単位（ms、点）。</summary>
        public string XOffsetUnit => Primary.XOffsetUnit;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Primary.PropertyChanged -= OnPrimaryChanged;
            Secondary.PropertyChanged -= OnSecondaryChanged;
            Primary.ComparePeer = null;
            Secondary.ComparePeer = null;
            Primary.ComparePartner = null;
            Secondary.ComparePartner = null;
            Primary.DisplayXOffset = 0;
            Secondary.DisplayXOffset = 0;

            // 相手のタブは、比べる前の目盛と、比べる前のグラフの並びに戻る（FR-033、ADR-020）
            Secondary.Scale = _secondaryOwnScale;
            Secondary.MaximizedChart = _secondaryOwnMaximizedChart;
        }

        private void ApplyOffsets()
        {
            bool okA = TryParseOffset(_primaryOffsetText, out double a);
            bool okB = TryParseOffset(_secondaryOffsetText, out double b);
            HasOffsetError = !okA || !okB;
            if (okA)
            {
                PrimaryOffset = a;
                Primary.DisplayXOffset = SupportsXOffset ? a : 0;
            }

            if (okB)
            {
                SecondaryOffset = b;
                Secondary.DisplayXOffset = SupportsXOffset ? b : 0;
            }

            UpdateOverlay();
        }

        private static bool TryParseOffset(string text, out double value)
        {
            string t = (text ?? string.Empty).Trim();
            if (t.Length == 0)
            {
                value = 0;
                return true;
            }

            value = Text.ParseNumber(t);
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private void OnPrimaryChanged(object? sender, PropertyChangedEventArgs e)
        {
            // 表示だけの設定（サーボ応答精度の列の表示・非表示など）は、主に合わせる
            Secondary.CopyDisplayOptionsFrom(Primary);
            if (e.PropertyName == nameof(AnalysisViewModelBase.MaximizedChart))
            {
                Secondary.MaximizedChart = Primary.MaximizedChart;
            }

            OnAnyChanged(e);
        }

        private void OnSecondaryChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AnalysisViewModelBase.Dataset))
            {
                SecondaryDatasetReplaced?.Invoke(this, EventArgs.Empty);
                return;
            }

            if (e.PropertyName == nameof(AnalysisViewModelBase.MaximizedChart))
            {
                // 並べるときは、どちらの側で押しても左右の同じグラフを一緒に大きくする（ADR-020）
                Primary.MaximizedChart = Secondary.MaximizedChart;
            }

            OnAnyChanged(e);
        }

        private void OnAnyChanged(PropertyChangedEventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            if (e.PropertyName == nameof(AnalysisViewModelBase.Charts) ||
                e.PropertyName == nameof(AnalysisViewModelBase.HasApplied) ||
                e.PropertyName == nameof(AnalysisViewModelBase.Dataset))
            {
                Update();
            }
        }

        private void Update()
        {
            bool can = Primary.CanOverlayWith(Secondary, out string reason);
            CanOverlay = can;
            OverlayUnavailableReason = can ? string.Empty : reason;
            if (!can && _mode == CompareMode.Overlay)
            {
                // 重ねている途中で半径が違うようになった（「解析」を押したとき）。並べるに切り替えて知らせる
                SetProperty(ref _mode, CompareMode.SideBySide, nameof(Mode));
                OnModeChanged();
                Notice = Text.Format("Compare_SwitchedToSideBySide", reason);
                return;
            }

            UpdateOverlay();
        }

        private void UpdateOverlay()
        {
            if (_mode == CompareMode.Overlay)
            {
                Overlay.Update(Primary.BuildOverlayCharts(Secondary), Primary.HasApplied && Secondary.HasApplied);
            }
        }

        private void OnModeChanged()
        {
            OnPropertyChanged(nameof(IsSideBySide));
            OnPropertyChanged(nameof(IsOverlay));

            // 並べるときは、自動の軸を左右でそろえる。重ねるときは 1 つのグラフなので要らない
            bool sideBySide = _mode == CompareMode.SideBySide;
            Primary.ComparePeer = sideBySide ? Secondary : null;
            Secondary.ComparePeer = sideBySide ? Primary : null;
            UpdateOverlay();
        }
    }

    /// <summary>
    /// 「重ねる」のグラフ。解析の画面のグラフの部品（Charts、HasData、HasApplied、Preview に結び付く）でそのまま描けるよう、同じ名前の値を持つ。
    /// </summary>
    public sealed class OverlayChartsViewModel : ObservableObject, ILayoutMemory
    {
        private IReadOnlyList<ChartModel> _charts = Array.Empty<ChartModel>();
        private bool _hasApplied;
        private string? _maximizedChart;

        public OverlayChartsViewModel(Type analysisViewModelType)
        {
            AnalysisViewModelType = analysisViewModelType ?? throw new ArgumentNullException(nameof(analysisViewModelType));
        }

        /// <summary>重ねたグラフの境界の位置（MVP の確認 #22）。</summary>
        public IDictionary<string, double[]> SplitLayout { get; } = new Dictionary<string, double[]>();

        /// <summary>重ねたグラフで 1 つだけ広く出しているグラフの名前（ADR-020。主・相手の並びとは別に持つ）。</summary>
        public string? MaximizedChart
        {
            get => _maximizedChart;
            set => SetProperty(ref _maximizedChart, value);
        }

        /// <summary>目盛（主の目盛。重ねたグラフの上でマウスで変えた範囲の書き戻し先。FR-035）。</summary>
        public ScaleState? Scale { get; internal set; }

        /// <summary>どの解析のグラフの部品で描くか。</summary>
        public Type AnalysisViewModelType { get; }

        public IReadOnlyList<ChartModel> Charts
        {
            get => _charts;
            private set => SetProperty(ref _charts, value);
        }

        /// <summary>両方のデータで計算したか（していなければ、重ねたグラフは出さない）。</summary>
        public bool HasApplied
        {
            get => _hasApplied;
            private set => SetProperty(ref _hasApplied, value);
        }

        /// <summary>グラフの部品のため（いつもデータはある）。</summary>
        public bool HasData => true;

        /// <summary>グラフの部品のため（重ねるときは X-Y の軌跡を出さない）。</summary>
        public ChartModel? Preview => null;

        internal void Update(IReadOnlyList<ChartModel> charts, bool bothApplied)
        {
            Charts = charts;
            HasApplied = bothApplied && charts.Count > 0;
        }
    }
}
