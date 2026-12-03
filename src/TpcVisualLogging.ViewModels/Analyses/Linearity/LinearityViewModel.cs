using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.Analysis.Linearity;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.ViewModels.Analyses.Linearity
{
    /// <summary>
    /// 直線精度の ViewModel（T058。FR-028〜FR-031）。
    /// 開いたときに、始点に最初の点、終点に最後の点、範囲に全体を入れる（目安。FR-029）。
    /// 軌跡と、軸別直線精度（L、Ex、Ey の 3 段。横軸は 3 段で共通）を 1 つの画面に出す（ADR-008）。
    /// </summary>
    public sealed class LinearityViewModel : AnalysisViewModel<LinearitySettings, LinearityResult>
    {
        public const string AxisLocusX = "LocusX";
        public const string AxisLocusY = "LocusY";
        public const string AxisIndex = "Index";
        public const string AxisL = "L";
        public const string AxisEx = "Ex";
        public const string AxisEy = "Ey";

        private static readonly LinearityCalculator Calculator = new LinearityCalculator();

        private string _startXText = string.Empty;
        private string _startYText = string.Empty;
        private string _endXText = string.Empty;
        private string _endYText = string.Empty;
        private string _rangeStartText = string.Empty;
        private string _rangeEndText = string.Empty;
        private bool _isInitialGuess;
        private bool _filling;

        public LinearityViewModel(AnalysisContext context, ColumnRequirement columns)
            : base(context, LinearityModule.ModuleId, columns)
        {
        }

        public string StartXText { get => _startXText; set => SetInput(ref _startXText, value); }

        public string StartYText { get => _startYText; set => SetInput(ref _startYText, value); }

        public string EndXText { get => _endXText; set => SetInput(ref _endXText, value); }

        public string EndYText { get => _endYText; set => SetInput(ref _endYText, value); }

        public string RangeStartText { get => _rangeStartText; set => SetInput(ref _rangeStartText, value); }

        public string RangeEndText { get => _rangeEndText; set => SetInput(ref _rangeEndText, value); }

        /// <summary>基準直線と範囲が、開いたときの初期値（最初と最後の点）のままか。目安の印を出す（FR-029）。</summary>
        public bool IsInitialGuess
        {
            get => _isInitialGuess;
            private set => SetProperty(ref _isInitialGuess, value);
        }

        /// <summary>X-Y の軌跡を、最初に「解析」を押すまで出す（基準直線の見当をつけるため。FR-010）。</summary>
        protected override bool ShowsLocusPreview => true;

        /// <summary>データを読み込んだら、基準直線と範囲の初期値を入れる（FR-029）。</summary>
        protected override void OnDatasetLoaded(Data.Dataset dataset) => FillInitialGuess();

        /// <summary>始点に最初の点、終点に最後の点、範囲に全体を入れる。</summary>
        public void FillInitialGuess()
        {
            var dataset = Dataset;
            var cols = SelectedColumns;
            if (dataset == null || !cols[0].HasValue || !cols[1].HasValue || dataset.PointCount == 0)
            {
                return;
            }

            var xs = dataset.Columns[cols[0]!.Value].Decimals;
            var ys = dataset.Columns[cols[1]!.Value].Decimals;
            if (xs == null || ys == null)
            {
                return;
            }

            _filling = true;
            try
            {
                int last = dataset.PointCount - 1;
                StartXText = Text.FormatNumber(xs[0]);
                StartYText = Text.FormatNumber(ys[0]);
                EndXText = Text.FormatNumber(xs[last]);
                EndYText = Text.FormatNumber(ys[last]);
                RangeStartText = Text.FormatNumber(1);
                RangeEndText = Text.FormatNumber(dataset.PointCount);
            }
            finally
            {
                _filling = false;
            }

            IsInitialGuess = true;
        }

        /// <summary>
        /// 状態のファイルから入力欄を戻す（T104）。戻した値が、データの最初と最後の点から作る初期値と同じなら「目安」の印を残す（FR-029）。
        /// </summary>
        public void RestoreInput(string startX, string startY, string endX, string endY, string rangeStart, string rangeEnd)
        {
            bool sameAsGuess = IsInitialGuess &&
                startX == StartXText && startY == StartYText && endX == EndXText && endY == EndYText &&
                rangeStart == RangeStartText && rangeEnd == RangeEndText;
            _filling = true;
            try
            {
                StartXText = startX;
                StartYText = startY;
                EndXText = endX;
                EndYText = endY;
                RangeStartText = rangeStart;
                RangeEndText = rangeEnd;
            }
            finally
            {
                _filling = false;
            }

            IsInitialGuess = sameAsGuess;
        }

        protected override LinearitySettings CaptureInputSettings() => new LinearitySettings(
            Text.ParseNumber(StartXText),
            Text.ParseNumber(StartYText),
            Text.ParseNumber(EndXText),
            Text.ParseNumber(EndYText),
            Text.ParseInt(RangeStartText) ?? 0,
            Text.ParseInt(RangeEndText) ?? 0);

        protected override IReadOnlyList<SettingsError> Validate(LinearitySettings settings, AnalysisInput input) => Calculator.Validate(settings, input);

        protected override LinearityResult Calculate(LinearitySettings settings, AnalysisInput input, CancellationToken cancellationToken) =>
            Calculator.Calculate(settings, input, cancellationToken);

        protected override ParityNotes GetParityNotes(LinearityResult result) => result.Notes;

        protected override IReadOnlyList<ChartModel> BuildCharts(LinearitySettings applied, LinearityResult result)
        {
            var xs = Dataset!.Columns[AppliedColumns![0]!.Value].Decimals!;
            var ys = Dataset!.Columns[AppliedColumns![1]!.Value].Decimals!;
            int from = result.RangeStart - 1;
            int count = result.RangeEnd - result.RangeStart + 1;
            var (numbers, start) = IndexNumbers(result, DisplayXOffset);

            string title = BuildTitle("Analysis_Linearity");
            string appliedText = Text.Format("Line_AppliedSettings", applied.StartX, applied.StartY, applied.EndX, applied.EndY, applied.RangeStart, applied.RangeEnd) + OffsetNote(DisplayXOffset);
            // TPC-Excel との違いは、解析の画面の下に一度だけ出す（ParityNoteTexts）。4 つのグラフに繰り返さない
            var notes = new List<string>();
            var index = new ChartAxis(IndexAxisLabel, Scale.Get(AxisIndex), scaleKey: AxisIndex);
            string indexScale = BuildScaleText((AxisIndex, IndexAxisLabel));

            ChartModel AxisChart(string name, string axisKey, string labelKey, double[] values, int color) => new ChartModel(
                name,
                title,
                index,
                new ChartAxis(Text.Get(labelKey), Scale.Get(axisKey), scaleKey: axisKey),
                new[] { new ChartSeries(name, numbers, Slice(values, from, count), SeriesStyle.Line, color, evenStartX: start, evenStepX: 1) },
                appliedSettingsText: appliedText,
                scaleText: JoinLines(indexScale, BuildScaleText((axisKey, Text.Get(labelKey)))),
                notes: notes);

            var locus = new ChartModel(
                "Locus",
                title,
                new ChartAxis("X", Scale.Get(AxisLocusX), scaleKey: AxisLocusX),
                new ChartAxis("Y", Scale.Get(AxisLocusY), scaleKey: AxisLocusY),
                new[]
                {
                    new ChartSeries(Text.Get("Line_SamplingData"), Slice(xs, from, count), Slice(ys, from, count), SeriesStyle.Points, 0, markerSize: 2),
                    new ChartSeries(Text.Get("Line_IdealLine"), new[] { applied.StartX, applied.EndX }, new[] { applied.StartY, applied.EndY }, SeriesStyle.Line, 3),
                },
                appliedSettingsText: appliedText,
                scaleText: BuildScaleText((AxisLocusX, "X"), (AxisLocusY, "Y")),
                notes: notes);

            return new[]
            {
                locus,
                AxisChart("L", AxisL, "Line_AxisL", result.L, 0),
                AxisChart("Ex", AxisEx, "Line_AxisEx", result.Ex, 1),
                AxisChart("Ey", AxisEy, "Line_AxisEy", result.Ey, 2),
            };
        }

        /// <summary>
        /// 重ねたグラフ（User Story 3 の受け入れ条件 4）。軌跡と L・Ex・Ey の 4 つのグラフに、2 つのデータを重ねる。
        /// 2 つのデータとも実線で、色と太さで見分け（1 つ目を太く、2 つ目を細く。MVP の確認 #19）、凡例にファイル名を出す。サンプリングデータは点（#20）。基準直線はデータごとに描く（設定は別に持つ。FR-034）。
        /// </summary>
        protected override IReadOnlyList<ChartModel> BuildOverlay(LinearitySettings applied, LinearityResult result,
            AnalysisViewModel<LinearitySettings, LinearityResult> other, LinearitySettings otherApplied, LinearityResult otherResult)
        {
            var o = (LinearityViewModel)other;
            string title = BuildOverlayTitle("Analysis_Linearity", other);
            string appliedText =
                OverlaySeriesName(this, Text.Format("Line_AppliedSettings", applied.StartX, applied.StartY, applied.EndX, applied.EndY, applied.RangeStart, applied.RangeEnd) + OffsetNote(DisplayXOffset)) + "\n" +
                OverlaySeriesName(other, Text.Format("Line_AppliedSettings", otherApplied.StartX, otherApplied.StartY, otherApplied.EndX, otherApplied.EndY, otherApplied.RangeStart, otherApplied.RangeEnd) + OffsetNote(other.DisplayXOffset));
            var notes = new List<string>();

            var (numA, startA) = IndexNumbers(result, DisplayXOffset);
            var (numB, startB) = IndexNumbers(otherResult, other.DisplayXOffset);
            int fromA = result.RangeStart - 1;
            int countA = numA.Length;
            int fromB = otherResult.RangeStart - 1;
            int countB = numB.Length;
            var xa = Dataset!.Columns[AppliedColumns![0]!.Value].Decimals!;
            var ya = Dataset!.Columns[AppliedColumns![1]!.Value].Decimals!;
            var xb = o.Dataset!.Columns[o.AppliedColumns![0]!.Value].Decimals!;
            var yb = o.Dataset!.Columns[o.AppliedColumns![1]!.Value].Decimals!;

            var locus = new ChartModel(
                "Locus",
                title,
                new ChartAxis("X", Scale.Get(AxisLocusX), scaleKey: AxisLocusX),
                new ChartAxis("Y", Scale.Get(AxisLocusY), scaleKey: AxisLocusY),
                new[]
                {
                    new ChartSeries(OverlaySeriesName(this, Text.Get("Line_SamplingData")), Slice(xa, fromA, countA), Slice(ya, fromA, countA), SeriesStyle.Points, 0, markerSize: 2),
                    new ChartSeries(OverlaySeriesName(this, Text.Get("Line_IdealLine")), new[] { applied.StartX, applied.EndX }, new[] { applied.StartY, applied.EndY }, SeriesStyle.Line, 3, lineWidth: OverlayFirstLineWidth),
                    new ChartSeries(OverlaySeriesName(other, Text.Get("Line_SamplingData")), Slice(xb, fromB, countB), Slice(yb, fromB, countB), SeriesStyle.Points, 2, markerSize: 2),
                    new ChartSeries(OverlaySeriesName(other, Text.Get("Line_IdealLine")), new[] { otherApplied.StartX, otherApplied.EndX }, new[] { otherApplied.StartY, otherApplied.EndY }, SeriesStyle.Line, 4, lineWidth: OverlaySecondLineWidth),
                },
                appliedSettingsText: appliedText,
                scaleText: BuildScaleText((AxisLocusX, "X"), (AxisLocusY, "Y")),
                notes: notes);

            var index = new ChartAxis(IndexAxisLabel, Scale.Get(AxisIndex), scaleKey: AxisIndex);
            string indexScale = BuildScaleText((AxisIndex, IndexAxisLabel));

            ChartModel AxisChart(string name, string axisKey, string labelKey, double[] a, double[] b) => new ChartModel(
                name,
                title,
                index,
                new ChartAxis(Text.Get(labelKey), Scale.Get(axisKey), scaleKey: axisKey),
                new[]
                {
                    new ChartSeries(OverlaySeriesName(this, name), numA, Slice(a, fromA, countA), SeriesStyle.Line, 0, evenStartX: startA, evenStepX: 1, lineWidth: OverlayFirstLineWidth),
                    new ChartSeries(OverlaySeriesName(other, name), numB, Slice(b, fromB, countB), SeriesStyle.Line, 2, evenStartX: startB, evenStepX: 1, lineWidth: OverlaySecondLineWidth),
                },
                appliedSettingsText: appliedText,
                scaleText: JoinLines(indexScale, BuildScaleText((axisKey, Text.Get(labelKey)))),
                notes: notes);

            return new[]
            {
                locus,
                AxisChart("L", AxisL, "Line_AxisL", result.L, otherResult.L),
                AxisChart("Ex", AxisEx, "Line_AxisEx", result.Ex, otherResult.Ex),
                AxisChart("Ey", AxisEy, "Line_AxisEy", result.Ey, otherResult.Ey),
            };
        }

        /// <summary>
        /// L・Ex・Ey の横軸の値（範囲の点）。点の番号か、範囲の中の番号（範囲の始まりを 1。FR-034b）に、ずらし量（FR-034a）を足す。表示だけ。
        /// </summary>
        private (double[] Numbers, double Start) IndexNumbers(LinearityResult r, double offset)
        {
            int count = r.RangeEnd - r.RangeStart + 1;
            double start = (IndexAxis == IndexAxisMode.RangeIndex ? 1 : r.RangeStart) + offset;
            var numbers = new double[count];
            for (int i = 0; i < count; i++)
            {
                numbers[i] = start + i;
            }

            return (numbers, start);
        }

        /// <summary>L・Ex・Ey の横軸の名前（点の番号／範囲の中の番号）。</summary>
        private string IndexAxisLabel => Text.Get(IndexAxis == IndexAxisMode.RangeIndex ? "Line_AxisRangeIndex" : "Line_AxisIndex");

        /// <summary>
        /// L・Ex・Ey の横軸の選び方（FR-034b）。目盛（ScaleState）に持つので、比べるときは両方に効く。初めは点の番号。
        /// </summary>
        public IndexAxisMode IndexAxis
        {
            get => Scale.IndexAxis;
            set
            {
                if (Scale.IndexAxis != value)
                {
                    Scale.IndexAxis = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>目盛（横軸の選び方を含む）が変わったら、選択の部品に知らせる（比べる相手との共有で変わることがある）。</summary>
        protected override void OnScaleStateChanged() => OnPropertyChanged(nameof(IndexAxis));

        /// <summary>横軸の選び方の選択肢（画面の選択の部品に使う）。</summary>
        public IReadOnlyList<IndexAxisOption> IndexAxisOptions { get; } = new[]
        {
            new IndexAxisOption(IndexAxisMode.PointNumber, Text.Get("Line_IndexPointNumber")),
            new IndexAxisOption(IndexAxisMode.RangeIndex, Text.Get("Line_IndexRangeIndex")),
        };

        /// <summary>L・Ex・Ey の横軸（点の番号）をずらせる（FR-034a）。</summary>
        public override bool SupportsXOffset => true;

        /// <summary>ずらし量は点の数で入れる。</summary>
        public override string XOffsetUnit => Text.Get("Compare_OffsetUnitPoints");

        private static double[] Slice(double[] values, int from, int count)
        {
            var result = new double[count];
            Array.Copy(values, from, result, 0, count);
            return result;
        }

        private static string JoinLines(string a, string b) =>
            string.IsNullOrEmpty(a) ? b : string.IsNullOrEmpty(b) ? a : a + "\n" + b;

        /// <summary>
        /// 入力欄の値を変える。変わった項目の名前は、呼び出したプロパティの名前で画面に知らせる
        /// （名前を渡さないと "SetInput" で知らせてしまい、画面ができたあとに入れた初期値が出ない。MVP の確認 #9）。
        /// </summary>
        private void SetInput(ref string field, string? value, [CallerMemberName] string? propertyName = null)
        {
            if (SetProperty(ref field, value ?? string.Empty, propertyName))
            {
                if (!_filling)
                {
                    IsInitialGuess = false;
                }

                OnInputChanged();
            }
        }
    }

    /// <summary>L・Ex・Ey の横軸の選び方の選択肢の 1 つ。</summary>
    public sealed class IndexAxisOption
    {
        public IndexAxisOption(IndexAxisMode mode, string label)
        {
            Mode = mode;
            Label = label;
        }

        public IndexAxisMode Mode { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }

    /// <summary>直線精度のモジュール（contracts/analysis-module.md）。</summary>
    public sealed class LinearityModule : IAnalysisModule
    {
        public const string ModuleId = "Linearity";

        public string Id => ModuleId;

        public string DisplayNameKey => "Analysis_Linearity";

        public int Order => 30;

        /// <summary>X と Y。説明行のないデータでは 1 列目と 2 列目（data-model §2）。役割からの選び方は US2 で足す。</summary>
        public ColumnRequirement Columns { get; } = new ColumnRequirement(new[] { "X", "Y" }, ColumnRequirement.MachinePositionPair, "ColumnUsage_MachinePair");

        public AnalysisViewModelBase CreateViewModel(AnalysisContext context) => new LinearityViewModel(context, Columns);

        /// <summary>
        /// 始点・終点・範囲を書く（T104）。範囲は入力欄の整数（読めなければ null）。L・Ex・Ey の横軸の選び方は目盛（scale の indexAxis）に書く。
        /// </summary>
        public JsonElement SaveSettings(AnalysisViewModelBase vm)
        {
            var l = (LinearityViewModel)vm;
            var applied = l.AppliedSettings;
            return SettingsJson.Build(
                w =>
                {
                    SettingsJson.WriteNumber(w, "startX", Text.ParseNumber(l.StartXText));
                    SettingsJson.WriteNumber(w, "startY", Text.ParseNumber(l.StartYText));
                    SettingsJson.WriteNumber(w, "endX", Text.ParseNumber(l.EndXText));
                    SettingsJson.WriteNumber(w, "endY", Text.ParseNumber(l.EndYText));
                    SettingsJson.WriteInt(w, "rangeStart", Text.ParseInt(l.RangeStartText));
                    SettingsJson.WriteInt(w, "rangeEnd", Text.ParseInt(l.RangeEndText));
                },
                applied == null ? null : w =>
                {
                    SettingsJson.WriteNumber(w, "startX", applied.StartX);
                    SettingsJson.WriteNumber(w, "startY", applied.StartY);
                    SettingsJson.WriteNumber(w, "endX", applied.EndX);
                    SettingsJson.WriteNumber(w, "endY", applied.EndY);
                    SettingsJson.WriteInt(w, "rangeStart", applied.RangeStart);
                    SettingsJson.WriteInt(w, "rangeEnd", applied.RangeEnd);
                });
        }

        public void LoadSettings(AnalysisViewModelBase vm, JsonElement settings)
        {
            var l = (LinearityViewModel)vm;
            var input = SettingsJson.Input(settings);
            l.RestoreInput(
                SettingsJson.ToText(SettingsJson.Number(input, "startX")),
                SettingsJson.ToText(SettingsJson.Number(input, "startY")),
                SettingsJson.ToText(SettingsJson.Number(input, "endX")),
                SettingsJson.ToText(SettingsJson.Number(input, "endY")),
                SettingsJson.ToText(SettingsJson.Int(input, "rangeStart")),
                SettingsJson.ToText(SettingsJson.Int(input, "rangeEnd")));

            var a = SettingsJson.Applied(settings);
            double? sx = SettingsJson.Number(a, "startX");
            double? sy = SettingsJson.Number(a, "startY");
            double? ex = SettingsJson.Number(a, "endX");
            double? ey = SettingsJson.Number(a, "endY");
            int? rs = SettingsJson.Int(a, "rangeStart");
            int? re = SettingsJson.Int(a, "rangeEnd");
            l.SetAppliedToRestore(sx.HasValue && sy.HasValue && ex.HasValue && ey.HasValue && rs.HasValue && re.HasValue
                ? new LinearitySettings(sx.Value, sy.Value, ex.Value, ey.Value, rs.Value, re.Value)
                : null);
        }
    }
}
