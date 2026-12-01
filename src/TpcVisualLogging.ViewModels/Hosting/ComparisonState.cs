using System;
using System.Collections.Generic;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TpcVisualLogging.ViewModels.Charts;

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
    /// 比べる組み合わせ（T082。data-model §3、FR-032〜FR-034、ADR-008、ADR-016）。
    /// 主（タブの解析）と相手（同じモジュールで作ったもう 1 つの解析）は、1 つの <see cref="Scales.ScaleState"/> を共有する（FR-033）。
    /// 解析の設定は主と相手で別に持つ（FR-034）。「重ねる」のグラフは解析の ViewModel が作る（ADR-008）。
    /// </summary>
    public sealed class ComparisonState : ObservableObject, IDisposable
    {
        private CompareMode _mode = CompareMode.SideBySide;
        private bool _canOverlay = true;
        private string _overlayUnavailableReason = string.Empty;
        private string _notice = string.Empty;
        private bool _disposed;

        public ComparisonState(AnalysisViewModelBase primary, AnalysisViewModelBase secondary)
        {
            Primary = primary ?? throw new ArgumentNullException(nameof(primary));
            Secondary = secondary ?? throw new ArgumentNullException(nameof(secondary));
            if (primary.GetType() != secondary.GetType())
            {
                throw new ArgumentException("比べるのは同じ解析どうし。", nameof(secondary));
            }

            // 目盛は 1 つだけ（FR-033。そろえない設定はない）
            Secondary.Scale = Primary.Scale;
            Secondary.CopyDisplayOptionsFrom(Primary);
            Overlay = new OverlayChartsViewModel(primary.GetType());
            Primary.PropertyChanged += OnPrimaryChanged;
            Secondary.PropertyChanged += OnAnyChanged;
            Update();
            OnModeChanged();
        }

        /// <summary>タブの解析（左）。</summary>
        public AnalysisViewModelBase Primary { get; }

        /// <summary>比べる相手（右）。設定は主とは別に持つ。</summary>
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

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Primary.PropertyChanged -= OnPrimaryChanged;
            Secondary.PropertyChanged -= OnAnyChanged;
            Primary.ComparePeer = null;
            Secondary.ComparePeer = null;
        }

        private void OnPrimaryChanged(object? sender, PropertyChangedEventArgs e)
        {
            // 表示だけの設定（サーボ応答精度の列の表示・非表示など）は、主に合わせる
            Secondary.CopyDisplayOptionsFrom(Primary);
            OnAnyChanged(sender, e);
        }

        private void OnAnyChanged(object? sender, PropertyChangedEventArgs e)
        {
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
            if (!sideBySide)
            {
                Overlay.Update(Primary.BuildOverlayCharts(Secondary), Primary.HasApplied && Secondary.HasApplied);
            }
        }
    }

    /// <summary>
    /// 「重ねる」のグラフ。解析の画面のグラフの部品（Charts、HasData、HasApplied、Preview に結び付く）でそのまま描けるよう、同じ名前の値を持つ。
    /// </summary>
    public sealed class OverlayChartsViewModel : ObservableObject
    {
        private IReadOnlyList<ChartModel> _charts = Array.Empty<ChartModel>();
        private bool _hasApplied;

        public OverlayChartsViewModel(Type analysisViewModelType)
        {
            AnalysisViewModelType = analysisViewModelType ?? throw new ArgumentNullException(nameof(analysisViewModelType));
        }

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
