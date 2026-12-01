using System.Collections.Generic;
using System.Linq;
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
                new ChartSeries(Text.Get("Slot_Series1"), result.TimeMs, result.Speed1, SeriesStyle.Line, 0,
                    visible: Series1Visible, evenStartX: 0, evenStepX: applied.ControlCycleMs),
                new ChartSeries(Text.Get("Slot_Series2"), result.TimeMs, result.Speed2, SeriesStyle.Line, 1,
                    visible: Series2Visible, evenStartX: 0, evenStepX: applied.ControlCycleMs),
            };

            // TPC-Excel との違いは、解析の画面の下に一度だけ出す（ParityNoteTexts）。グラフの注記には入れない
            var notes = new List<string> { Text.Format("Servo_QuantizationNote", result.QuantizationErrorPps) };

            return new[]
            {
                new ChartModel(
                    "Main",
                    BuildTitle("Analysis_ServoResponse"),
                    new ChartAxis(Text.Get("Servo_AxisTime"), Scale.Get(AxisTime)),
                    new ChartAxis(Text.Get("Servo_AxisSpeed"), Scale.Get(AxisSpeed)),
                    series,
                    // 計算に使った設定は、選んだ単位で出す（ADR-017）
                    appliedSettingsText: applied.Unit == ControlCycleUnit.Us
                        ? Text.Format("Servo_AppliedSettingsUs", applied.ControlCycleMs * 1000)
                        : Text.Format("Servo_AppliedSettings", applied.ControlCycleMs),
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
    }
}
