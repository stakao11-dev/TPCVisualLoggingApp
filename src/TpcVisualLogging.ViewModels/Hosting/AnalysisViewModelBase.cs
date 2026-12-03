using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.Data;
using TpcVisualLogging.Localization;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Scales;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>
    /// どの解析にも共通の ViewModel（contracts/analysis-module.md「ViewModel の層」、data-model §3）。
    /// 解析のタブ 1 つにあたる。解析を先に選んで、データなしで作り、あとからデータを読み込む（ADR-016）。
    /// 入力欄の設定と計算に使った設定の 2 つを持ち、「解析」を押したときだけ計算し直す（FR-013）。
    /// 解析の名前で分岐する処理は、ここに書かない（原則 III）。
    /// </summary>
    public abstract class AnalysisViewModelBase : ObservableObject, ILayoutMemory
    {
        private IReadOnlyList<ChartModel> _charts = Array.Empty<ChartModel>();
        private IReadOnlyList<ChartModel> _ownCharts = Array.Empty<ChartModel>();
        private string? _maximizedChart;
        private AnalysisViewModelBase? _comparePeer;
        private double _displayXOffset;
        private AnalysisViewModelBase? _comparePartner;
        private bool _isInputDifferentFromApplied;
        private bool _hasApplied;
        private DateTime? _lastAnalyzedAt;
        private IReadOnlyList<SettingsError> _validationErrors = Array.Empty<SettingsError>();
        private ParityNotes _parityNotes = ParityNotes.None;
        private bool _isBusy;
        private ScaleState _scale;
        private Dataset? _dataset;
        private ChartModel? _preview;
        private int?[] _selectedColumns;
        private IReadOnlyList<ColumnOption> _columnOptions = Array.Empty<ColumnOption>();
        private string _columnRolesSummary = string.Empty;

        protected AnalysisViewModelBase(AnalysisContext context, string moduleId, ColumnRequirement columns)
        {
            Context = context ?? throw new ArgumentNullException(nameof(context));
            ModuleId = moduleId;
            ColumnRequirement = columns ?? throw new ArgumentNullException(nameof(columns));
            _selectedColumns = new int?[columns.Slots.Count];
            ColumnSlots = columns.Slots.Select((name, i) => new ColumnSlotViewModel(this, i, name)).ToList();
            _scale = new ScaleState();
            _scale.Changed += OnScaleChanged;
            RunCommand = new AsyncRelayCommand(RunAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions);
            ResetScaleCommand = new RelayCommand(() => Scale.ResetAxes());
            if (context.Dataset != null)
            {
                SetDatasetCore(context.Dataset);
            }
        }

        public AnalysisContext Context { get; }

        public string ModuleId { get; }

        /// <summary>このタブのデータ。まだ読み込んでいなければ null（ADR-016）。</summary>
        public Dataset? Dataset
        {
            get => _dataset;
            private set
            {
                if (SetProperty(ref _dataset, value))
                {
                    OnPropertyChanged(nameof(HasData));
                    OnPropertyChanged(nameof(ColumnNames));
                }
            }
        }

        /// <summary>データを読み込んだか。</summary>
        public bool HasData => _dataset != null;

        /// <summary>データの列の名前（説明行の文字はそのまま。訳さない。FR-002、FR-046）。説明行のない列は「列 n」。</summary>
        public IReadOnlyList<string> ColumnNames =>
            _dataset == null
                ? Array.Empty<string>()
                : (IReadOnlyList<string>)_dataset.Columns.Select(c => c.HeaderText ?? Text.Format("Column_Unnamed", c.Index + 1)).ToList();

        public ColumnRequirement ColumnRequirement { get; }

        /// <summary>枠ごとに選んだ列の番号（0 始まり）。選んでいなければ null。</summary>
        public IReadOnlyList<int?> SelectedColumns => _selectedColumns;

        /// <summary>解析に使う列の枠ごとの選択（画面の Analysis.Columns.&lt;枠の名前&gt;。FR-015）。</summary>
        public IReadOnlyList<ColumnSlotViewModel> ColumnSlots { get; }

        /// <summary>解析に使える列（10 進の列）の選択肢。</summary>
        public IReadOnlyList<ColumnOption> ColumnOptions
        {
            get => _columnOptions;
            private set => SetProperty(ref _columnOptions, value);
        }

        /// <summary>列の役割の短いまとめ（例: 「9 列」「3 列。不明な項目 1」。帯の「列の役割…」の横に出す。MVP の確認 #13）。</summary>
        public string ColumnRolesSummary
        {
            get => _columnRolesSummary;
            private set => SetProperty(ref _columnRolesSummary, value);
        }

        /// <summary>
        /// 列の役割の画面（別の画面。FR-006、MVP の確認 #12〜#14）を作る。直した役割は「OK」のときだけ反映する。データがなければ null。
        /// </summary>
        public ColumnRolesViewModel? CreateColumnRolesEditor()
        {
            if (_dataset == null)
            {
                return null;
            }

            var usedAs = new Dictionary<int, string>();
            for (int i = 0; i < _selectedColumns.Length; i++)
            {
                if (_selectedColumns[i] is int column && !usedAs.ContainsKey(column))
                {
                    usedAs[column] = ColumnRequirement.Slots[i];
                }
            }

            string usage = ColumnRequirement.UsageKey == null ? string.Empty : Text.Get(ColumnRequirement.UsageKey);
            return new ColumnRolesViewModel(_dataset, usedAs, usage, ApplyColumnRoles);
        }

        /// <summary>データはあるが、解析に使う列を選んでいない枠がある（「列を選んでください」の状態。FR-015）。</summary>
        public bool NeedsColumnSelection => _dataset != null && _selectedColumns.Any(c => !c.HasValue);

        /// <summary>今のグラフの計算に使った列。</summary>
        public IReadOnlyList<int?>? AppliedColumns { get; protected set; }

        /// <summary>目盛。比べるときは、2 つのデータで同じものを共有する（FR-033）。</summary>
        public ScaleState Scale
        {
            get => _scale;
            set
            {
                if (value == null)
                {
                    throw new ArgumentNullException(nameof(value));
                }

                if (ReferenceEquals(_scale, value))
                {
                    return;
                }

                _scale.Changed -= OnScaleChanged;
                _scale = value;
                _scale.Changed += OnScaleChanged;
                OnPropertyChanged();
                RebuildCharts();
                OnScaleStateChanged();
            }
        }

        /// <summary>
        /// グラフのモデル。「並べる」とき（<see cref="ComparePeer"/> があるとき）は、自動の軸を相手のグラフとそろえたもの（FR-033）。
        /// </summary>
        public IReadOnlyList<ChartModel> Charts
        {
            get => _charts;
            protected set
            {
                _ownCharts = value ?? Array.Empty<ChartModel>();
                UpdateCharts();
                _comparePeer?.UpdateCharts();
            }
        }

        /// <summary>グラフの境界の位置（直線精度の軌跡と L・Ex・Ey など。MVP の確認 #22）。</summary>
        public IDictionary<string, double[]> SplitLayout { get; } = new Dictionary<string, double[]>();

        /// <summary>1 つだけ広く出しているグラフの名前（ADR-020。並べるときは <see cref="ComparisonState"/> が左右で同じにする）。</summary>
        public string? MaximizedChart
        {
            get => _maximizedChart;
            set => SetProperty(ref _maximizedChart, value);
        }

        /// <summary>この解析だけから作ったグラフのモデル（相手とそろえる前。「重ねる」や相手のそろえ方に使う）。</summary>
        public IReadOnlyList<ChartModel> OwnCharts => _ownCharts;

        /// <summary>
        /// 「並べる」の相手（ComparisonState が決める）。あれば、自動の軸を相手とそろえる。比べるのをやめると null。
        /// </summary>
        public AnalysisViewModelBase? ComparePeer
        {
            get => _comparePeer;
            internal set
            {
                if (ReferenceEquals(_comparePeer, value))
                {
                    return;
                }

                _comparePeer = value;
                UpdateCharts();
            }
        }

        private void UpdateCharts()
        {
            var charts = _comparePeer == null ? _ownCharts : ChartHarmonizer.Harmonize(_ownCharts, _comparePeer._ownCharts);
            SetProperty(ref _charts, charts, nameof(Charts));
        }

        /// <summary>
        /// 比べている相手（並べる・重ねるのどちらでも。ComparisonState が決める）。比べていなければ null。
        /// 目盛は共通なので、目盛をデータに合わせるとき（真円精度の偏差スケールの「データに合わせる」）に相手のデータも見る（FR-022）。
        /// </summary>
        public AnalysisViewModelBase? ComparePartner
        {
            get => _comparePartner;
            internal set => _comparePartner = value;
        }

        /// <summary>
        /// 相手のデータと「重ねる」ことができるか（contracts/analysis-module.md。真円精度は計算に使った半径が同じときだけ。FR-032）。
        /// できないときは、その理由を <paramref name="reason"/> に入れる。
        /// </summary>
        public virtual bool CanOverlayWith(AnalysisViewModelBase other, out string reason)
        {
            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// 相手のデータと重ねたグラフのモデル（FR-032。2 つのデータを見分けのつく描き方で、凡例にファイル名）。
        /// どちらかがまだ計算していなければ空。
        /// </summary>
        public virtual IReadOnlyList<ChartModel> BuildOverlayCharts(AnalysisViewModelBase other) => Array.Empty<ChartModel>();

        /// <summary>
        /// 比べるときに、表示だけの設定（サーボ応答精度の列の表示・非表示など）を相手にそろえる。目盛は ScaleState を共有するので要らない。
        /// </summary>
        public virtual void CopyDisplayOptionsFrom(AnalysisViewModelBase other)
        {
        }

        /// <summary>
        /// 比べるときの横軸のずらし量（FR-034a、ADR-018）。表示だけを変え、計算の結果は変えない。比べていないときは 0。
        /// 単位は <see cref="XOffsetUnit"/>（サーボ応答精度は ms、直線精度は点の数）。
        /// </summary>
        public double DisplayXOffset
        {
            get => _displayXOffset;
            internal set
            {
                if (SetProperty(ref _displayXOffset, value))
                {
                    RebuildCharts();
                }
            }
        }

        /// <summary>横軸のずらし量を使う解析か（時間や点の番号を横軸に持つ解析。真円精度は使わない）。</summary>
        public virtual bool SupportsXOffset => false;

        /// <summary>横軸のずらし量の単位の名前（画面に出す）。</summary>
        public virtual string XOffsetUnit => string.Empty;

        /// <summary>
        /// ずらし量をマウス（▲▼、ホイール）で変えるときの 1 刻み（MVP の確認 #18）。1 点ぶんの横の幅にする。
        /// </summary>
        public virtual double XOffsetStep => 1;

        /// <summary>ずらしているときに、グラフに出す設定の文に添える文（FR-016a）。ずらしていなければ空。</summary>
        protected string OffsetNote(double offset) =>
            offset == 0 ? string.Empty : " " + Text.Format("Compare_OffsetApplied", offset.ToString("+0.###;-0.###", CultureInfo.CurrentCulture), XOffsetUnit);

        /// <summary>値をずらした写しを作る（ずらし量が 0 なら元の配列）。</summary>
        protected static double[] Shift(double[] values, double offset)
        {
            if (offset == 0)
            {
                return values;
            }

            var result = new double[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                result[i] = values[i] + offset;
            }

            return result;
        }

        /// <summary>重ねたグラフのタイトル（解析の名前、2 つのファイル名）。</summary>
        protected string BuildOverlayTitle(string analysisNameKey, AnalysisViewModelBase other)
        {
            string name = Strings.ResourceManager.GetString(analysisNameKey, CultureInfo.CurrentUICulture) ?? analysisNameKey;
            return name + "\n" + Text.Format("Compare_OverlayFiles", _dataset?.SourceFileName ?? string.Empty, other.Dataset?.SourceFileName ?? string.Empty);
        }

        /// <summary>
        /// 重ねたときの線の太さ（MVP の確認 #19、#20）。2 つのデータとも実線にし、色と太さで見分ける。
        /// 下に描く 1 つ目を太く、上に描く 2 つ目を細くして、重なっても両方が見えるようにする。
        /// </summary>
        protected const float OverlayFirstLineWidth = 2.5f;

        /// <summary>重ねたときの 2 つ目のデータの線の太さ（上に描く）。</summary>
        protected const float OverlaySecondLineWidth = 1f;

        /// <summary>重ねたグラフの凡例の名前（「ファイル名: 系列の名前」）。</summary>
        protected static string OverlaySeriesName(AnalysisViewModelBase owner, string series) =>
            Text.Format("Compare_SeriesName", owner.Dataset?.SourceFileName ?? string.Empty, series);

        /// <summary>
        /// X-Y の軌跡（FR-010。ADR-016）。<see cref="ShowsLocusPreview"/> の解析だけが、データを読み込んでから
        /// 最初に「解析」を押すまで持つ。中心・半径・基準直線の見当をつけるため。
        /// </summary>
        public ChartModel? Preview
        {
            get => _preview;
            private set => SetProperty(ref _preview, value);
        }

        /// <summary>入力欄の値が、今のグラフの計算に使った設定と違うか（FR-013 の印）。</summary>
        public bool IsInputDifferentFromApplied
        {
            get => _isInputDifferentFromApplied;
            private set => SetProperty(ref _isInputDifferentFromApplied, value);
        }

        /// <summary>一度でも計算したか（データを読み込み直すと false に戻る）。</summary>
        public bool HasApplied
        {
            get => _hasApplied;
            protected set
            {
                if (SetProperty(ref _hasApplied, value) && value)
                {
                    Preview = null;
                }
            }
        }

        /// <summary>最後に計算した日時（タイトルに出す。FR-016）。</summary>
        public DateTime? LastAnalyzedAt
        {
            get => _lastAnalyzedAt;
            protected set => SetProperty(ref _lastAnalyzedAt, value);
        }

        /// <summary>「解析」を押したときの設定の誤り。</summary>
        public IReadOnlyList<SettingsError> ValidationErrors
        {
            get => _validationErrors;
            protected set
            {
                if (SetProperty(ref _validationErrors, value))
                {
                    OnPropertyChanged(nameof(ValidationMessages));
                }
            }
        }

        /// <summary>設定の誤りの文（画面に出す）。</summary>
        public IReadOnlyList<string> ValidationMessages => _validationErrors.Select(Text.ErrorMessage).ToList();

        /// <summary>TPC-Excel との違い（FR-044）。</summary>
        public ParityNotes ParityNotes
        {
            get => _parityNotes;
            protected set
            {
                if (SetProperty(ref _parityNotes, value))
                {
                    OnPropertyChanged(nameof(ParityNoteTexts));
                }
            }
        }

        /// <summary>TPC-Excel との違いの文（解析の画面の下に一度だけ出す。FR-044、research R19）。</summary>
        public IReadOnlyList<string> ParityNoteTexts => _parityNotes.Notes.Select(Text.ParityText).ToList();

        /// <summary>計算中か。</summary>
        public bool IsBusy
        {
            get => _isBusy;
            protected set => SetProperty(ref _isBusy, value);
        }

        /// <summary>「解析」ボタン。</summary>
        public IAsyncRelayCommand RunCommand { get; }

        /// <summary>
        /// X-Y の軌跡を出す解析か（真円精度・直線精度は true、サーボ応答精度は false。FR-010）。
        /// </summary>
        protected virtual bool ShowsLocusPreview => false;

        /// <summary>
        /// データを読み込む（置き換える）。列の既定を選び直し、計算に使った設定、結果、グラフを消す。
        /// 入力欄の値は残す（spec の Edge Cases）。<see cref="OnDatasetLoaded"/> で解析ごとの処理（直線精度の初期値など）を行う。
        /// </summary>
        public void LoadDataset(Dataset dataset)
        {
            if (dataset == null)
            {
                throw new ArgumentNullException(nameof(dataset));
            }

            ResetResult();
            SetDatasetCore(dataset);
            OnInputChanged();
        }

        /// <summary>枠に列を選ぶ（null で選ばない）。入力欄の変更と同じ扱い。</summary>
        public void SetColumn(int slot, int? columnIndex)
        {
            if (columnIndex.HasValue && (_dataset == null || columnIndex.Value < 0 || columnIndex.Value >= _dataset.Columns.Count))
            {
                throw new ArgumentOutOfRangeException(nameof(columnIndex));
            }

            if (_selectedColumns[slot] == columnIndex)
            {
                return;
            }

            _selectedColumns[slot] = columnIndex;
            OnPropertyChanged(nameof(SelectedColumns));
            OnColumnSelectionChanged();
            OnInputChanged();
            if (!HasApplied)
            {
                Preview = BuildPreview();
            }
        }

        /// <summary>「解析」。設定を検査し、別のスレッドで計算する。計算中にもう一度呼ぶと、前の計算を取り消す。</summary>
        public abstract Task RunAsync();

        /// <summary>
        /// 状態のファイルから開いたときに、解析に使う列を戻す（T105）。枠の数より少なければ、足りない枠は今のまま。
        /// 範囲の外の番号は <see cref="ArgumentOutOfRangeException"/>（壊れたファイル）。
        /// </summary>
        public void RestoreColumns(IReadOnlyList<int?> columns)
        {
            if (columns == null)
            {
                throw new ArgumentNullException(nameof(columns));
            }

            for (int i = 0; i < columns.Count && i < _selectedColumns.Length; i++)
            {
                SetColumn(i, columns[i]);
            }
        }

        /// <summary>
        /// 状態のファイルから開いたときに、計算に使った設定（モジュールの LoadSettings が渡したもの）で計算し直す（T105。data-model §5）。
        /// 結果はファイルに書かないので、開くたびに計算する。<paramref name="appliedColumns"/> が null なら今選んでいる列で計算する。
        /// 最後に計算した日時は、保存したときの日時に戻す（null なら今の日時）。計算に使った設定がなければ何もしない。
        /// </summary>
        public abstract Task RestoreAppliedAsync(IReadOnlyList<int?>? appliedColumns, DateTime? lastAnalyzedAt);

        /// <summary>利用者が列の役割を直した（作業全体の変更。FR-039a）。</summary>
        public event EventHandler? ColumnRolesEdited;

        /// <summary>入力欄が変わったら呼ぶ。グラフは変えず、違いの印だけを更新する。</summary>
        protected void OnInputChanged() => IsInputDifferentFromApplied = HasApplied && !InputEqualsApplied();

        /// <summary>入力欄の値（列を含む）が、計算に使った値と同じか。</summary>
        protected abstract bool InputEqualsApplied();

        /// <summary>計算に使った設定と結果から、グラフのモデルを作り直す（目盛が変わったときなど）。</summary>
        protected abstract void RebuildCharts();

        /// <summary>計算に使った設定と結果を消す（データを読み込み直したとき）。</summary>
        protected abstract void ResetResult();

        /// <summary>データを読み込んだあとの、解析ごとの処理（直線精度の初期値など）。</summary>
        protected virtual void OnDatasetLoaded(Dataset dataset)
        {
        }

        /// <summary>計算の状態を消す（派生の ResetResult から呼ぶ）。</summary>
        protected void ClearAppliedState()
        {
            AppliedColumns = null;
            HasApplied = false;
            LastAnalyzedAt = null;
            ParityNotes = ParityNotes.None;
            ValidationErrors = Array.Empty<SettingsError>();
            Charts = Array.Empty<ChartModel>();
        }

        /// <summary>選んだ列の値。データがない、選んでいない枠がある、Decimal でない列があれば null。</summary>
        protected AnalysisInput? BuildInput(IReadOnlyList<int?> columns)
        {
            if (_dataset == null)
            {
                return null;
            }

            var series = new double[columns.Count][];
            for (int i = 0; i < columns.Count; i++)
            {
                var index = columns[i];
                if (!index.HasValue)
                {
                    return null;
                }

                var values = _dataset.Columns[index.Value].Decimals;
                if (values == null)
                {
                    return null;
                }

                series[i] = values;
            }

            return new AnalysisInput(series);
        }

        /// <summary>タイトル（解析の名前、最後に計算した日時、ファイル名。FR-016）。</summary>
        protected string BuildTitle(string analysisNameKey)
        {
            string name = Strings.ResourceManager.GetString(analysisNameKey, CultureInfo.CurrentUICulture) ?? analysisNameKey;
            string when = LastAnalyzedAt?.ToString("G", CultureInfo.CurrentCulture) ?? string.Empty;
            return name + "\n" + when + "\n" + (_dataset?.SourceFileName ?? string.Empty);
        }

        /// <summary>
        /// 今の目盛の値（グラフの隅に出す。FR-038、User Story 4 の受け入れ条件 5）。
        /// <paramref name="axes"/> は（軸の名前, 画面の名前）の組。範囲を決めていない軸は「自動」と出す。
        /// </summary>
        protected string BuildScaleText(params (string Axis, string Label)[] axes) =>
            BuildScaleText(axes.Select(a => (a.Axis, a.Label, (AxisRange?)null)).ToArray());

        /// <summary>
        /// 今の目盛の値。範囲を決めていない軸は、初めの範囲（真円精度の ±7R/6 など）があればそれを、なければ「自動」と出す。
        /// </summary>
        protected string BuildScaleText(params (string Axis, string Label, AxisRange? Default)[] axes)
        {
            var parts = new List<string>();
            foreach (var (axis, label, initial) in axes)
            {
                if ((Scale.Get(axis) ?? initial) is { } r)
                {
                    parts.Add(string.Format(CultureInfo.CurrentCulture, "{0}: {1:G6} – {2:G6}", label, r.Min, r.Max));
                }
                else
                {
                    parts.Add(label + ": " + Text.Get("Scale_Auto"));
                }
            }

            return string.Join("\n", parts);
        }

        private void SetDatasetCore(Dataset dataset)
        {
            var selected = ColumnRequirement.SelectDefault(dataset).ToArray();
            if (selected.Length != ColumnRequirement.Slots.Count)
            {
                throw new InvalidOperationException("既定の列の数が枠の数と違う。");
            }

            _selectedColumns = selected;
            Dataset = dataset;
            ColumnOptions = BuildColumnOptions(dataset);
            ColumnRolesSummary = BuildColumnRolesSummary(dataset);
            foreach (var slot in ColumnSlots)
            {
                slot.NeedsReview = false;
            }
            OnPropertyChanged(nameof(SelectedColumns));
            OnColumnSelectionChanged();
            OnDatasetLoaded(dataset);
            Preview = BuildPreview();
        }

        private static IReadOnlyList<ColumnOption> BuildColumnOptions(Dataset dataset) =>
            dataset.Columns.Where(c => c.ValueKind == ValueKind.Decimal).Select(c => new ColumnOption(c)).ToList();

        private void OnColumnSelectionChanged()
        {
            foreach (var slot in ColumnSlots)
            {
                slot.Refresh();
            }

            OnPropertyChanged(nameof(NeedsColumnSelection));
        }

        private static string BuildColumnRolesSummary(Dataset dataset)
        {
            int unknown = dataset.Columns.Count(c => c.Role.Item == ItemKind.Unknown);
            return unknown == 0
                ? Text.Format("ColumnRoles_Summary", dataset.Columns.Count)
                : Text.Format("ColumnRoles_SummaryUnknown", dataset.Columns.Count, unknown);
        }

        /// <summary>
        /// 列の役割の画面の「OK」（FR-006）。役割を直し、利用者が直した印を付ける。
        /// 選んである列は変えない（MVP の確認 #11）。選択肢は同じ一覧のまま名前だけを変える。
        /// 役割から選ぶ列が今の列と違うようになった枠には、確かめてほしい印を付ける。まだ選んでいない枠は、直した役割で選ぶ。
        /// </summary>
        private void ApplyColumnRoles(IReadOnlyList<(int Index, ColumnRole Role)> changes)
        {
            if (_dataset == null || changes.Count == 0)
            {
                return;
            }

            foreach (var (index, role) in changes)
            {
                _dataset.Columns[index].SetRole(role, byUser: true);
            }

            foreach (var option in _columnOptions)
            {
                option.RefreshLabel();
            }

            ColumnRolesSummary = BuildColumnRolesSummary(_dataset);
            var defaults = ColumnRequirement.SelectDefault(_dataset);
            for (int i = 0; i < _selectedColumns.Length && i < defaults.Count; i++)
            {
                if (!_selectedColumns[i].HasValue)
                {
                    if (defaults[i].HasValue && !_selectedColumns.Contains(defaults[i]))
                    {
                        SetColumn(i, defaults[i]);
                    }
                }
                else if (defaults[i] != _selectedColumns[i])
                {
                    ColumnSlots[i].NeedsReview = true;
                }
            }

            OnColumnSelectionChanged();
            ColumnRolesEdited?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>選んだ 2 つの列の X-Y の軌跡（ShowsLocusPreview の解析だけ）。</summary>
        private ChartModel? BuildPreview()
        {
            if (!ShowsLocusPreview || _dataset == null || _selectedColumns.Length < 2 ||
                !_selectedColumns[0].HasValue || !_selectedColumns[1].HasValue)
            {
                return null;
            }

            var x = _dataset.Columns[_selectedColumns[0]!.Value];
            var y = _dataset.Columns[_selectedColumns[1]!.Value];
            if (x.Decimals == null || y.Decimals == null)
            {
                return null;
            }

            var names = ColumnNames;
            return new ChartModel(
                "Preview",
                Text.Get("Preview_Header") + "\n" + _dataset.SourceFileName,
                new ChartAxis(names[x.Index]),
                new ChartAxis(names[y.Index]),
                new[] { new ChartSeries(_dataset.SourceFileName, x.Decimals, y.Decimals, SeriesStyle.Points, 0, markerSize: 2) });
        }

        private void OnScaleChanged(object? sender, EventArgs e)
        {
            RebuildCharts();
            OnScaleStateChanged();
        }

        /// <summary>
        /// 目盛が変わったとき（マウス、「表示範囲を元に戻す」、比べる相手との共有）の、解析ごとの処理（真円精度の偏差スケールの入力欄を合わせる、など）。
        /// </summary>
        protected virtual void OnScaleStateChanged()
        {
        }

        /// <summary>
        /// 帯の「目盛」の「表示範囲を元に戻す」（すべての軸を初めの表示範囲に戻す。FR-035、ADR-019）。
        /// 比べるときは目盛が共通なので、両方のグラフが戻る。
        /// </summary>
        public IRelayCommand ResetScaleCommand { get; }
    }

    /// <summary>
    /// 設定と結果の型を持つ解析の ViewModel。解析ごとの ViewModel はこれを継ぐ。
    /// TSettings は値で比べられる（Equals を実装した）型にする。
    /// </summary>
    public abstract class AnalysisViewModel<TSettings, TResult> : AnalysisViewModelBase
        where TSettings : class
        where TResult : class
    {
        private CancellationTokenSource? _cts;
        private TSettings? _appliedToRestore;

        protected AnalysisViewModel(AnalysisContext context, string moduleId, ColumnRequirement columns)
            : base(context, moduleId, columns)
        {
        }

        /// <summary>今のグラフの計算に使った設定（まだ計算していなければ null）。</summary>
        public TSettings? AppliedSettings { get; private set; }

        /// <summary>今のグラフの計算の結果。</summary>
        public TResult? Result { get; private set; }

        /// <summary>入力欄の値を、設定の値として取り出したもの（状態のファイルに書くとき、モジュールが使う）。</summary>
        public TSettings InputSettings => CaptureInputSettings();

        /// <summary>
        /// 状態のファイルから開くときに、計算に使った設定を渡す（モジュールの LoadSettings が呼ぶ）。
        /// 計算は <see cref="RestoreAppliedAsync"/> で行う。null なら、まだ計算していない状態のまま。
        /// </summary>
        public void SetAppliedToRestore(TSettings? applied) => _appliedToRestore = applied;

        public override async Task RestoreAppliedAsync(IReadOnlyList<int?>? appliedColumns, DateTime? lastAnalyzedAt)
        {
            var applied = _appliedToRestore;
            _appliedToRestore = null;
            if (applied == null || Dataset == null)
            {
                return;
            }

            await ApplyAsync(applied, (appliedColumns ?? SelectedColumns).ToArray(), lastAnalyzedAt).ConfigureAwait(true);
        }

        public override Task RunAsync()
        {
            if (Dataset == null)
            {
                ValidationErrors = new[] { new SettingsError("Data", SettingsErrorCode.NoData) };
                return Task.CompletedTask;
            }

            return ApplyAsync(CaptureInputSettings(), SelectedColumns.ToArray(), null);
        }

        /// <summary>
        /// 設定と列で計算し、計算に使った設定とグラフにする。<paramref name="analyzedAt"/> が null なら今の日時を最後に計算した日時にする。
        /// </summary>
        private async Task ApplyAsync(TSettings settings, int?[] columns, DateTime? analyzedAt)
        {
            var input = BuildInput(columns);
            if (input == null)
            {
                ValidationErrors = new[] { new SettingsError("Columns", SettingsErrorCode.ColumnsNotSelected) };
                return;
            }

            var errors = Validate(settings, input);
            ValidationErrors = errors;
            if (errors.Count > 0)
            {
                return;
            }

            _cts?.Cancel();
            var cts = new CancellationTokenSource();
            _cts = cts;
            IsBusy = true;
            var dataset = Dataset;
            try
            {
                var result = await Task.Run(() => Calculate(settings, input, cts.Token), cts.Token).ConfigureAwait(true);
                if (cts.IsCancellationRequested || !ReferenceEquals(dataset, Dataset))
                {
                    return;
                }

                AppliedSettings = settings;
                AppliedColumns = columns;
                Result = result;
                LastAnalyzedAt = analyzedAt ?? Context.Clock();
                HasApplied = true;
                ParityNotes = GetParityNotes(result);
                OnResultApplied(settings, result);
                RebuildCharts();
                OnInputChanged();
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                // 新しい「解析」で取り消された。結果は使わない
            }
            finally
            {
                if (ReferenceEquals(_cts, cts))
                {
                    IsBusy = false;
                    _cts = null;
                }

                cts.Dispose();
            }
        }

        /// <summary>入力欄の値を、変わらない設定の値として取り出す。</summary>
        protected abstract TSettings CaptureInputSettings();

        protected abstract IReadOnlyList<SettingsError> Validate(TSettings settings, AnalysisInput input);

        /// <summary>計算（別のスレッドで呼ばれる）。</summary>
        protected abstract TResult Calculate(TSettings settings, AnalysisInput input, CancellationToken cancellationToken);

        protected abstract ParityNotes GetParityNotes(TResult result);

        /// <summary>計算に使った設定と結果、今の目盛から、グラフのモデルを作る。</summary>
        protected abstract IReadOnlyList<ChartModel> BuildCharts(TSettings applied, TResult result);

        /// <summary>結果を使う前の追加の処理（必要な解析だけが上書きする）。</summary>
        protected virtual void OnResultApplied(TSettings applied, TResult result)
        {
        }

        public override IReadOnlyList<ChartModel> BuildOverlayCharts(AnalysisViewModelBase other)
        {
            if (other is AnalysisViewModel<TSettings, TResult> o && GetType() == o.GetType() &&
                AppliedSettings != null && Result != null && Dataset != null &&
                o.AppliedSettings != null && o.Result != null && o.Dataset != null)
            {
                return BuildOverlay(AppliedSettings, Result, o, o.AppliedSettings, o.Result);
            }

            return Array.Empty<ChartModel>();
        }

        /// <summary>
        /// 重ねたグラフのモデルを作る（解析ごとに上書きする）。この解析が 1 つ目、<paramref name="other"/> が 2 つ目。
        /// 2 つ目は、色と描き方（破線など）を変えて見分けられるようにする。
        /// </summary>
        protected virtual IReadOnlyList<ChartModel> BuildOverlay(TSettings applied, TResult result,
            AnalysisViewModel<TSettings, TResult> other, TSettings otherApplied, TResult otherResult) => Array.Empty<ChartModel>();

        protected override bool InputEqualsApplied() =>
            AppliedSettings != null && CaptureInputSettings().Equals(AppliedSettings) &&
            AppliedColumns != null && AppliedColumns.SequenceEqual(SelectedColumns);

        protected override void RebuildCharts()
        {
            if (AppliedSettings != null && Result != null && Dataset != null)
            {
                Charts = BuildCharts(AppliedSettings, Result);
            }
        }

        protected override void ResetResult()
        {
            _cts?.Cancel();
            AppliedSettings = null;
            Result = null;
            ClearAppliedState();
        }
    }
}
