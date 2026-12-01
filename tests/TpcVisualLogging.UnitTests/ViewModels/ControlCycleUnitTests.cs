using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Localization;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>制御周期の単位（T137。ADR-017、FR-016a、FR-017、FR-021）。</summary>
    [TestFixture]
    public class ControlCycleUnitTests
    {
        private static ServoResponseViewModel Create() =>
            Create<ServoResponseViewModel>(ServoResponseModule.ModuleId, LoadSample("servosmpl1.csv"));

        [Test]
        public void DefaultUnit_IsMs()
        {
            Assert.That(Create().ControlCycleUnit, Is.EqualTo(ControlCycleUnit.Ms));
        }

        [Test]
        public async Task Microseconds_GiveSameResultAsMilliseconds()
        {
            var us = Create();
            us.ControlCycleUnit = ControlCycleUnit.Us;
            us.ControlCycleText = "625";
            await us.RunAsync();

            var ms = Create();
            ms.ControlCycleText = "0.625";
            await ms.RunAsync();

            Assert.That(us.AppliedSettings!.ControlCycleMs, Is.EqualTo(0.625));
            Assert.That(us.Result!.Speed1, Is.EqualTo(ms.Result!.Speed1));
            Assert.That(us.Result!.TimeMs, Is.EqualTo(ms.Result!.TimeMs));
        }

        [Test]
        public async Task AppliedSettingsText_UsesChosenUnit()
        {
            var vm = Create();
            vm.ControlCycleUnit = ControlCycleUnit.Us;
            vm.ControlCycleText = "625";

            await vm.RunAsync();

            Assert.That(vm.Charts.Single().AppliedSettingsText, Is.EqualTo(string.Format(Strings.Servo_AppliedSettingsUs, 625)));
            Assert.That(vm.Charts.Single().XAxis.Label, Is.EqualTo(Strings.Servo_AxisTime), "グラフの横軸は ms のまま");
        }

        [Test]
        public async Task NonIntegerMs_IsNotedEvenWhenEnteredInMicroseconds()
        {
            var vm = Create();
            vm.ControlCycleUnit = ControlCycleUnit.Us;

            vm.ControlCycleText = "625";
            await vm.RunAsync();
            Assert.That(vm.ParityNoteTexts, Does.Contain(Strings.Parity_NonIntegerCycle), "625 μs = 0.625 ms は整数の ms ではない");

            vm.ControlCycleText = "4000";
            await vm.RunAsync();
            Assert.That(vm.ParityNoteTexts, Has.None.EqualTo(Strings.Parity_NonIntegerCycle), "4000 μs = 4 ms は整数の ms");
        }

        [Test]
        public async Task ChangingUnit_MarksDifference()
        {
            var vm = Create();
            vm.ControlCycleText = "4";
            await vm.RunAsync();

            vm.ControlCycleUnit = ControlCycleUnit.Us;

            Assert.That(vm.IsInputDifferentFromApplied, Is.True);
        }

        [Test]
        public async Task Quantization_UsesMilliseconds()
        {
            var vm = Create();
            vm.ControlCycleUnit = ControlCycleUnit.Us;
            vm.ControlCycleText = "4000";

            await vm.RunAsync();

            Assert.That(vm.Charts.Single().Notes, Does.Contain(string.Format(Strings.Servo_QuantizationNote, 250)));
        }
    }
}
