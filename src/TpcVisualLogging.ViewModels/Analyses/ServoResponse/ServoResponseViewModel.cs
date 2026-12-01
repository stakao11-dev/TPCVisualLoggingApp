using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.Analysis.ServoResponse;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.ViewModels.Analyses.ServoResponse
{
    /// <summary>
    /// サーボ応答精度の ViewModel（T056。FR-017〜FR-021）。
    /// 1 つのグラフに 2 つの列の速度を描き、列ごとに表示・非表示を切り替えられる。
    /// </summary>
    public sealed class ServoResponseViewModel : AnalysisViewModel<ServoResponseSettings, ServoResponseResult>
    {
        public const string AxisTime = "Time";
        public const string AxisSpeed = "Speed";

        private static readonly ServoResponseCalculator Calculator = new ServoResponseCalculator();

        private string _controlCycleText = string.Empty;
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

        protected override ServoResponseSettings CaptureInputSettings() => new ServoResponseSettings(Text.ParseNumber(ControlCycleText));

        protected override IReadOnlyList<SettingsError> Validate(ServoResponseSettings settings, AnalysisInput input) => Calculator.Validate(settings, input);

        protected override ServoResponseResult Calculate(ServoResponseSettings settings, AnalysisInput input, CancellationToken cancellationToken) =>
            Calculator.Calculate(settings, input, cancellationToken);

        protected override ParityNotes GetParityNotes(ServoResponseResult result) => result.Notes;

        protected override IReadOnlyList<ChartModel> BuildCharts(ServoResponseSettings applied, ServoResponseResult result)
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
                    appliedSettingsText: Text.Format("Servo_AppliedSettings", applied.ControlCycleMs),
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
        public ColumnRequirement Columns { get; } = new ColumnRequirement(new[] { "Series1", "Series2" });

        public AnalysisViewModelBase CreateViewModel(AnalysisContext context) => new ServoResponseViewModel(context, Columns);
    }
}
