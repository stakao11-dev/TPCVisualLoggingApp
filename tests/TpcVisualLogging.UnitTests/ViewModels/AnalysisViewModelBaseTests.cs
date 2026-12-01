using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 解析の ViewModel に共通の動き（T028。data-model §3「状態の移り変わり」、FR-013、FR-016）。
    /// </summary>
    [TestFixture]
    public class AnalysisViewModelBaseTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 1, 10, 15, 30);

        private static FakeAnalysisViewModel Create()
        {
            var module = new FakeAnalysisModule();
            return (FakeAnalysisViewModel)module.CreateViewModel(new AnalysisContext(FakeData.Dataset(), () => Now));
        }

        [Test]
        public void BeforeRun_NothingIsApplied()
        {
            var vm = Create();

            Assert.That(vm.HasApplied, Is.False);
            Assert.That(vm.Charts, Is.Empty);
            Assert.That(vm.IsInputDifferentFromApplied, Is.False);
            Assert.That(vm.LastAnalyzedAt, Is.Null);
            Assert.That(vm.SelectedColumns, Is.EqualTo(new int?[] { 0 }));
        }

        [Test]
        public async Task Run_AppliesInputAndBuildsCharts()
        {
            var vm = Create();
            vm.Factor = 2;

            await vm.RunAsync();

            Assert.That(vm.HasApplied, Is.True);
            Assert.That(vm.IsInputDifferentFromApplied, Is.False);
            Assert.That(vm.AppliedSettings!.Factor, Is.EqualTo(2));
            Assert.That(vm.LastAnalyzedAt, Is.EqualTo(Now));
            Assert.That(vm.Charts.Single().Series.Single().Y, Is.EqualTo(new[] { 2.0, 4, 6, 8, 10 }));
            Assert.That(vm.Charts.Single().AppliedSettingsText, Is.EqualTo("factor=2"));
        }

        [Test]
        public async Task ChangingInput_MarksDifferenceButKeepsChart()
        {
            var vm = Create();
            vm.Factor = 2;
            await vm.RunAsync();
            var before = vm.Charts;

            vm.Factor = 3;

            Assert.That(vm.IsInputDifferentFromApplied, Is.True);
            Assert.That(vm.Charts, Is.SameAs(before), "入力欄を変えただけではグラフは変わらない");
            Assert.That(vm.AppliedSettings!.Factor, Is.EqualTo(2));
            Assert.That(vm.CalculationCount, Is.EqualTo(1), "入力欄を変えただけでは計算し直さない");
        }

        [Test]
        public async Task RunAgain_ClearsDifference()
        {
            var vm = Create();
            vm.Factor = 2;
            await vm.RunAsync();
            vm.Factor = 3;

            await vm.RunAsync();

            Assert.That(vm.IsInputDifferentFromApplied, Is.False);
            Assert.That(vm.Charts.Single().AppliedSettingsText, Is.EqualTo("factor=3"));
        }

        [Test]
        public async Task RevertingInput_ClearsDifference()
        {
            var vm = Create();
            vm.Factor = 2;
            await vm.RunAsync();

            vm.Factor = 3;
            vm.Factor = 2;

            Assert.That(vm.IsInputDifferentFromApplied, Is.False);
        }

        [Test]
        public async Task ChangingColumns_MarksDifference()
        {
            var vm = Create();
            await vm.RunAsync();

            vm.SetColumn(0, 1);

            Assert.That(vm.IsInputDifferentFromApplied, Is.True);
        }

        [Test]
        public async Task InvalidInput_DoesNotCalculateAndShowsErrors()
        {
            var vm = Create();
            vm.Factor = 0;

            await vm.RunAsync();

            Assert.That(vm.HasApplied, Is.False);
            Assert.That(vm.CalculationCount, Is.EqualTo(0));
            Assert.That(vm.ValidationErrors.Single().Code, Is.EqualTo(SettingsErrorCode.MustBePositive));
        }

        [Test]
        public async Task ValidRunAfterInvalid_ClearsErrors()
        {
            var vm = Create();
            vm.Factor = 0;
            await vm.RunAsync();

            vm.Factor = 1;
            await vm.RunAsync();

            Assert.That(vm.ValidationErrors, Is.Empty);
            Assert.That(vm.HasApplied, Is.True);
        }

        [Test]
        public async Task MissingColumn_DoesNotCalculate()
        {
            var vm = Create();
            vm.SetColumn(0, null);

            await vm.RunAsync();

            Assert.That(vm.HasApplied, Is.False);
            Assert.That(vm.ValidationErrors.Single().Code, Is.EqualTo(SettingsErrorCode.ColumnsNotSelected));
        }

        [Test]
        public async Task RunningAgainWhileBusy_CancelsPreviousCalculation()
        {
            var vm = Create();
            using var gate = new ManualResetEventSlim(false);
            vm.Gate = gate;
            vm.Factor = 2;

            var first = vm.RunAsync();
            vm.Factor = 5;
            var second = vm.RunAsync();
            gate.Set();
            await Task.WhenAll(first, second);

            Assert.That(vm.AppliedSettings!.Factor, Is.EqualTo(5), "あとから押した「解析」の結果が残る");
            Assert.That(vm.IsBusy, Is.False);
            Assert.That(vm.IsInputDifferentFromApplied, Is.False);
        }

        [Test]
        public async Task Title_HasAnalysisNameDateAndFileName()
        {
            var vm = Create();

            await vm.RunAsync();

            var title = vm.Charts.Single().Title;
            Assert.That(title, Does.Contain("fake.csv"));
            Assert.That(title, Does.Contain(Now.ToString("G", System.Globalization.CultureInfo.CurrentCulture)));
        }

        [Test]
        public async Task ScaleChange_RebuildsChartsWithoutRecalculation()
        {
            var vm = Create();
            await vm.RunAsync();

            vm.Scale.Set("x", new TpcVisualLogging.ViewModels.Scales.AxisRange(0, 10));

            Assert.That(vm.CalculationCount, Is.EqualTo(1), "目盛は計算し直さない（FR-013）");
            Assert.That(vm.Charts.Single().XAxis.Range!.Value.Max, Is.EqualTo(10));
        }
    }
}
