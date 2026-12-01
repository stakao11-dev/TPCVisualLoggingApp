using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Localization;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Charts;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>サーボ応答精度の ViewModel（T047。User Story 1 の受け入れ条件 2、8、FR-016a、FR-019、FR-020、FR-021）。</summary>
    [TestFixture]
    public class ServoResponseViewModelTests
    {
        private static ServoResponseViewModel Create() =>
            Create<ServoResponseViewModel>(ServoResponseModule.ModuleId, LoadSample("servosmpl1.csv"));

        [Test]
        public void DefaultColumns_AreFirstAndSecond()
        {
            Assert.That(Create().SelectedColumns, Is.EqualTo(new int?[] { 0, 1 }));
        }

        [Test]
        public async Task Run_BuildsSpeedChartWithQuantizationNote()
        {
            var vm = Create();
            vm.ControlCycleText = "4";

            await vm.RunAsync();

            var chart = vm.Charts.Single();
            Assert.That(chart.XAxis.Label, Is.EqualTo(Strings.Servo_AxisTime));
            Assert.That(chart.YAxis.Label, Is.EqualTo(Strings.Servo_AxisSpeed));
            Assert.That(chart.Series.Count, Is.EqualTo(2));
            Assert.That(chart.Series.All(s => s.Style == SeriesStyle.Line && s.IsEvenlySpaced), Is.True);
            Assert.That(chart.Series[0].X.Length, Is.EqualTo(1512));
            Assert.That(chart.Series[0].EvenStepX, Is.EqualTo(4));
            Assert.That(chart.Notes, Does.Contain(string.Format(Strings.Servo_QuantizationNote, 250)));
            Assert.That(chart.AppliedSettingsText, Is.EqualTo(string.Format(Strings.Servo_AppliedSettings, 4)));
            Assert.That(Lines(chart.Title), Is.EqualTo(new[] { Strings.Analysis_ServoResponse, Now.ToString("G"), "servosmpl1.csv" }));
        }

        [Test]
        public async Task HidingSeries_KeepsResultAndRemovesItFromChart()
        {
            var vm = Create();
            vm.ControlCycleText = "4";
            await vm.RunAsync();

            vm.Series2Visible = false;

            Assert.That(vm.Charts.Single().Series[1].Visible, Is.False);
            Assert.That(vm.Charts.Single().Series[0].Visible, Is.True);
            Assert.That(vm.IsInputDifferentFromApplied, Is.False, "表示・非表示は解析の設定ではない");
        }

        [Test]
        public async Task NonIntegerCycle_ShowsParityNote()
        {
            var vm = Create();
            vm.ControlCycleText = "0.5";

            await vm.RunAsync();

            Assert.That(vm.ParityNoteTexts, Does.Contain(Strings.Parity_NonIntegerCycle));
            Assert.That(vm.Charts.Single().Notes, Has.None.EqualTo(Strings.Parity_NonIntegerCycle), "TPC-Excel との違いは解析の画面の下に一度だけ出す");
        }

        [Test]
        public async Task InvalidCycle_ShowsLocalizedError()
        {
            var vm = Create();
            vm.ControlCycleText = "abc";

            await vm.RunAsync();

            Assert.That(vm.HasApplied, Is.False);
            Assert.That(vm.ValidationMessages.Single(), Is.EqualTo(string.Format(Strings.Error_NotFinite, Strings.Field_ControlCycleMs)));
        }
    }
}
