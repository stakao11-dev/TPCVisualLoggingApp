using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.Analysis.ServoResponse;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.ViewModels.Analyses.ServoResponse
{
    /// <summary>制御周期の入力の単位（ADR-017）。計算はいつも ms の値で行う。</summary>
    public enum ControlCycleUnit
    {
        Ms,
        Us,
    }

    /// <summary>
    /// サーボ応答精度の入力欄の設定（ms に直した制御周期と、入力の単位）。
    /// 単位も比べるので、単位を変えると「入力欄が違う」の印が付く。計算には ms の値だけを渡す。
    /// </summary>
    public sealed record ServoInputSettings(double ControlCycleMs, ControlCycleUnit Unit)
    {
        public ServoResponseSettings ToCalculation() => new ServoResponseSettings(ControlCycleMs);
    }

    /// <summary>
    /// サーボ応答精度の ViewModel（T056。FR-017〜FR-021）。
    /// 1 つのグラフに 2 つの列の速度を描き、列ごとに表示・非表示を切り替えられる。
    /// </summary>
    public sealed class ServoResponseViewModel : AnalysisViewModel<ServoInputSettings, ServoResponseResult>
    {
        public const string AxisTime = "Time";
        public const string AxisSpeed = "Speed";

        private static readonly ServoResponseCalculator Calculator = new ServoResponseCalculator();

        private string _controlCycleText = string.Empty;
        private ControlCycleUnit _controlCycleUnit = ControlCycleUnit.Ms;
        private bool _series1Visible = true;
        private bool _series2Visible = true;

        public ServoResponseViewModel(AnalysisContext context, ColumnRequirement columns)
            : base(context, ServoResponseModule.ModuleId, columns)
        {
        }

        /// <summary>制御周期 [ms] の入力欄（小数も入れられる。FR-017）。</summary>
        public string ControlCycleText
        {
            get => _controlCycleText;
            set
            {
                if (SetProperty(ref _controlCycleText, value ?? string.Empty))
                {
                    OnInputChanged();
                }
            }
        }

        /// <summary>制御周期の入力の単位（初めは ms。ADR-017）。</summary>
        public ControlCycleUnit ControlCycleUnit
        {
            get => _controlCycleUnit;
            set
            {
                if (SetProperty(ref _controlCycleUnit, value))
                {
                    OnInputChanged();
                }
            }
        }

        /// <summary>単位の選択肢（画面の選択の部品に使う）。</summary>
        public System.Collections.Generic.IReadOnlyList<ControlCycleUnit> ControlCycleUnits { get; } = new[] { ControlCycleUnit.Ms, ControlCycleUnit.Us };

        /// <summary>第 1 列を表示するか（表示だけ。解析の設定ではない。FR-019）。</summary>
        public bool Series1Visible
        {
            get => _series1Visible;
            set
            {
                if (SetProperty(ref _series1Visible, value))
                {
                    RebuildCharts();
                }
            }
        }

        /// <summary>第 2 列を表示するか。</summary>
        public bool Series2Visible
        {
            get => _series2Visible;
            set
            {
                if (SetProperty(ref _series2Visible, value))
                {
                    RebuildCharts();
                }
            }
        }

        protected override ServoInputSettings CaptureInputSettings()
        {
            double value = Text.ParseNumber(ControlCycleText);
            double ms = ControlCycleUnit == ControlCycleUnit.Us ? value / 1000 : value;
            return new ServoInputSettings(ms, ControlCycleUnit);
        }

        protected override IReadOnlyList<SettingsError> Validate(ServoInputSettings settings, AnalysisInput input) =>
            Calculator.Validate(settings.ToCalculation(), input);

        protected override ServoResponseResult Calculate(ServoInputSettings settings, AnalysisInput input, CancellationToken cancellationToken) =>
            Calculator.Calculate(settings.ToCalculation(), input, cancellationToken);

        protected override ParityNotes GetParityNotes(ServoResponseResult result) => result.Notes;

        protected override IReadOnlyList<ChartModel> BuildCharts(ServoInputSettings applied, ServoResponseResult result)
        {
            var series = new[]
            {
                new ChartSeries(Text.Get("Slot_Series1"), Shift(result.TimeMs, DisplayXOffset), result.Speed1, SeriesStyle.Line, 0,
                    visible: Series1Visible, evenStartX: DisplayXOffset, evenStepX: applied.ControlCycleMs),
                new ChartSeries(Text.Get("Slot_Series2"), Shift(result.TimeMs, DisplayXOffset), result.Speed2, SeriesStyle.Line, 1,
                    visible: Series2Visible, evenStartX: DisplayXOffset, evenStepX: applied.ControlCycleMs),
            };

            // TPC-Excel との違いは、解析の画面の下に一度だけ出す（ParityNoteTexts）。グラフの注記には入れない
            var notes = new List<string> { Text.Format("Servo_QuantizationNote", result.QuantizationErrorPps) };

            return new[]
            {
                new ChartModel(
                    "Main",
                    BuildTitle("Analysis_ServoResponse"),
                    new ChartAxis(Text.Get("Servo_AxisTime"), Scale.Get(AxisTime), scaleKey: AxisTime),
                    new ChartAxis(Text.Get("Servo_AxisSpeed"), Scale.Get(AxisSpeed), scaleKey: AxisSpeed),
                    series,
                    // 計算に使った設定は、選んだ単位で出す（ADR-017）
                    appliedSettingsText: (applied.Unit == ControlCycleUnit.Us
                        ? Text.Format("Servo_AppliedSettingsUs", applied.ControlCycleMs * 1000)
                        : Text.Format("Servo_AppliedSettings", applied.ControlCycleMs)) + OffsetNote(DisplayXOffset),
                    scaleText: BuildScaleText((AxisTime, Text.Get("Servo_AxisTime")), (AxisSpeed, Text.Get("Servo_AxisSpeed"))),
                    notes: notes),
            };
        }

        /// <summary>横軸（時間）をずらせる（FR-034a）。</summary>
        public override bool SupportsXOffset => true;

        /// <summary>ずらし量は ms で入れる（中の時間と同じ単位）。</summary>
        public override string XOffsetUnit => Text.Get("Compare_OffsetUnitMs");

        /// <summary>
        /// ずらし量の 1 刻みは、そのデータの制御周期（1 点ぶん。MVP の確認 #18）。まだ計算していなければ入力欄の制御周期、それも読めなければ 1 ms。
        /// </summary>
        public override double XOffsetStep
        {
            get
            {
                if (AppliedSettings != null)
                {
                    return AppliedSettings.ControlCycleMs;
                }

                double ms = CaptureInputSettings().ControlCycleMs;
                return ms > 0 && !double.IsInfinity(ms) ? ms : 1;
            }
        }

        /// <summary>列の表示・非表示は、比べるときは主に合わせる（表示だけの設定。FR-019）。</summary>
        public override void CopyDisplayOptionsFrom(AnalysisViewModelBase other)
        {
            if (other is ServoResponseViewModel o)
            {
                Series1Visible = o.Series1Visible;
                Series2Visible = o.Series2Visible;
            }
        }

        /// <summary>
        /// 重ねたグラフ（User Story 3 の受け入れ条件 5）。速度の変化を見るので 2 つのデータとも実線で、色と太さで見分け（1 つ目を太く、2 つ目を細く。MVP の確認 #19、#20）、凡例にファイル名を出す。
        /// 制御周期はデータごとに違ってよい（時間はそれぞれの制御周期で決まる）。
        /// </summary>
        protected override IReadOnlyList<ChartModel> BuildOverlay(ServoInputSettings applied, ServoResponseResult result,
            AnalysisViewModel<ServoInputSettings, ServoResponseResult> other, ServoInputSettings otherApplied, ServoResponseResult otherResult)
        {
            var series = new[]
            {
                new ChartSeries(OverlaySeriesName(this, Text.Get("Slot_Series1")), Shift(result.TimeMs, DisplayXOffset), result.Speed1, SeriesStyle.Line, 0,
                    visible: Series1Visible, evenStartX: DisplayXOffset, evenStepX: applied.ControlCycleMs, lineWidth: OverlayFirstLineWidth),
                new ChartSeries(OverlaySeriesName(this, Text.Get("Slot_Series2")), Shift(result.TimeMs, DisplayXOffset), result.Speed2, SeriesStyle.Line, 1,
                    visible: Series2Visible, evenStartX: DisplayXOffset, evenStepX: applied.ControlCycleMs, lineWidth: OverlayFirstLineWidth),
                new ChartSeries(OverlaySeriesName(other, Text.Get("Slot_Series1")), Shift(otherResult.TimeMs, other.DisplayXOffset), otherResult.Speed1, SeriesStyle.Line, 2,
                    visible: Series1Visible, evenStartX: other.DisplayXOffset, evenStepX: otherApplied.ControlCycleMs, lineWidth: OverlaySecondLineWidth),
                new ChartSeries(OverlaySeriesName(other, Text.Get("Slot_Series2")), Shift(otherResult.TimeMs, other.DisplayXOffset), otherResult.Speed2, SeriesStyle.Line, 4,
                    visible: Series2Visible, evenStartX: other.DisplayXOffset, evenStepX: otherApplied.ControlCycleMs, lineWidth: OverlaySecondLineWidth),
            };

            string Applied(ServoInputSettings s) => s.Unit == ControlCycleUnit.Us
                ? Text.Format("Servo_AppliedSettingsUs", s.ControlCycleMs * 1000)
                : Text.Format("Servo_AppliedSettings", s.ControlCycleMs);

            var notes = new List<string>
            {
                OverlaySeriesName(this, Text.Format("Servo_QuantizationNote", result.QuantizationErrorPps)),
                OverlaySeriesName(other, Text.Format("Servo_QuantizationNote", otherResult.QuantizationErrorPps)),
            };

            return new[]
            {
                new ChartModel(
                    "Main",
                    BuildOverlayTitle("Analysis_ServoResponse", other),
                    new ChartAxis(Text.Get("Servo_AxisTime"), Scale.Get(AxisTime), scaleKey: AxisTime),
                    new ChartAxis(Text.Get("Servo_AxisSpeed"), Scale.Get(AxisSpeed), scaleKey: AxisSpeed),
                    series,
                    appliedSettingsText: OverlaySeriesName(this, Applied(applied) + OffsetNote(DisplayXOffset)) + "\n" + OverlaySeriesName(other, Applied(otherApplied) + OffsetNote(other.DisplayXOffset)),
                    scaleText: BuildScaleText((AxisTime, Text.Get("Servo_AxisTime")), (AxisSpeed, Text.Get("Servo_AxisSpeed"))),
                    notes: notes),
            };
        }
    }

    /// <summary>サーボ応答精度のモジュール（contracts/analysis-module.md）。</summary>
    public sealed class ServoResponseModule : IAnalysisModule
    {
        public const string ModuleId = "ServoResponse";

        public string Id => ModuleId;

        public string DisplayNameKey => "Analysis_ServoResponse";

        public int Order => 10;

        /// <summary>第 1 列と第 2 列。説明行のないデータでは 1 列目と 2 列目（data-model §2）。役割からの選び方は US2 で足す。</summary>
        public ColumnRequirement Columns { get; } = new ColumnRequirement(new[] { "Series1", "Series2" }, ColumnRequirement.CommandAndMachineOfSameAxis, "ColumnUsage_CommandMachine");

        public AnalysisViewModelBase CreateViewModel(AnalysisContext context) => new ServoResponseViewModel(context, Columns);

        /// <summary>
        /// 制御周期はいつも ms の値（<c>controlCycleMs</c>）と、入力欄の単位（<c>controlCycleUnit</c>: <c>"ms"</c> か <c>"us"</c>）で書く
        /// （T104。contracts/state-file.md、ADR-017）。第 1 列・第 2 列の表示・非表示は書かない。
        /// </summary>
        public JsonElement SaveSettings(AnalysisViewModelBase vm)
        {
            var s = (ServoResponseViewModel)vm;
            var input = s.InputSettings;
            var applied = s.AppliedSettings;
            return SettingsJson.Build(w => Write(w, input), applied == null ? null : w => Write(w, applied));
        }

        public void LoadSettings(AnalysisViewModelBase vm, JsonElement settings)
        {
            var s = (ServoResponseViewModel)vm;
            var input = SettingsJson.Input(settings);
            var unit = ParseUnit(SettingsJson.String(input, "controlCycleUnit"));
            s.ControlCycleUnit = unit;
            double? ms = SettingsJson.Number(input, "controlCycleMs");
            s.ControlCycleText = ms.HasValue ? Text.FormatNumber(InUnit(ms.Value, unit)) : string.Empty;

            var applied = SettingsJson.Applied(settings);
            double? appliedMs = SettingsJson.Number(applied, "controlCycleMs");
            s.SetAppliedToRestore(appliedMs.HasValue
                ? new ServoInputSettings(appliedMs.Value, ParseUnit(SettingsJson.String(applied, "controlCycleUnit")))
                : null);
        }

        private static void Write(Utf8JsonWriter w, ServoInputSettings settings)
        {
            SettingsJson.WriteNumber(w, "controlCycleMs", settings.ControlCycleMs);
            w.WriteString("controlCycleUnit", settings.Unit == ControlCycleUnit.Us ? "us" : "ms");
        }

        /// <summary>入力欄の単位（ないとき、知らない値のときは ms）。</summary>
        private static ControlCycleUnit ParseUnit(string? text) =>
            string.Equals(text, "us", System.StringComparison.Ordinal) ? ControlCycleUnit.Us : ControlCycleUnit.Ms;

        /// <summary>
        /// ms の値を入力欄の単位の値にする。μs は 1000 倍にし、小数の誤差（625.0000000000001 など）が出たら丸める。
        /// </summary>
        private static double InUnit(double ms, ControlCycleUnit unit)
        {
            if (unit != ControlCycleUnit.Us)
            {
                return ms;
            }

            double us = ms * 1000;
            double rounded = System.Math.Round(us, 6);
            return System.Math.Abs(rounded - us) <= 1e-9 * System.Math.Max(1, System.Math.Abs(us)) ? rounded : us;
        }
    }
}
