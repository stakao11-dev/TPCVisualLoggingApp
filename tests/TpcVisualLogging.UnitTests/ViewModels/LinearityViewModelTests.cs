using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Localization;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Charts;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>直線精度の ViewModel（T049。User Story 1 の受け入れ条件 4、5、FR-029、FR-031）。</summary>
    [TestFixture]
    public class LinearityViewModelTests
    {
        private static LinearityViewModel Create() =>
            Create<LinearityViewModel>(LinearityModule.ModuleId, LoadSample("linsmpl1.csv"));

        [Test]
        public void Opening_FillsInitialGuessFromFirstAndLastPoints()
        {
            var vm = Create();

            Assert.That(vm.StartXText, Is.EqualTo("1"));
            Assert.That(vm.StartYText, Is.EqualTo("0"));
            Assert.That(vm.EndXText, Is.EqualTo("300001"));
            Assert.That(vm.EndYText, Is.EqualTo("400000"));
            Assert.That(vm.RangeStartText, Is.EqualTo("1"));
            Assert.That(vm.RangeEndText, Is.EqualTo("1743"));
            Assert.That(vm.IsInitialGuess, Is.True, "目安であることを画面で分かるようにする");
        }

        [Test]
        public void EditingReferenceLine_ClearsInitialGuessMark()
        {
            var vm = Create();

            vm.StartXText = "0";

            Assert.That(vm.IsInitialGuess, Is.False);
        }

        [Test]
        public async Task Run_BuildsLocusAndThreeAxisCharts()
        {
            var vm = Create();
            vm.StartXText = "0";
            vm.EndXText = "300000";

            await vm.RunAsync();

            Assert.That(vm.Charts.Select(c => c.Name), Is.EqualTo(new[] { "Locus", "L", "Ex", "Ey" }));
            var locus = vm.Charts[0];
            Assert.That(locus.Series.Select(s => s.Name), Is.EqualTo(new[] { Strings.Line_SamplingData, Strings.Line_IdealLine }));
            Assert.That(locus.Series[0].Style, Is.EqualTo(SeriesStyle.Points));
            Assert.That(locus.Series[1].X, Is.EqualTo(new[] { 0.0, 300000 }));
            Assert.That(locus.Series[1].Y, Is.EqualTo(new[] { 0.0, 400000 }));

            foreach (var c in vm.Charts.Skip(1))
            {
                Assert.That(c.XAxis.Label, Is.EqualTo(Strings.Line_AxisIndex));
                Assert.That(c.Series.Single().EvenStartX, Is.EqualTo(1));
                Assert.That(c.Series.Single().EvenStepX, Is.EqualTo(1));
                Assert.That(c.Series.Single().Y.Length, Is.EqualTo(1743));
            }

            Assert.That(vm.Charts[1].YAxis.Label, Is.EqualTo(Strings.Line_AxisL));
            Assert.That(vm.Charts[1].Series.Single().Y[0], Is.EqualTo(0.8).Within(1e-12), "(1, 0) の L");
            Assert.That(vm.Charts[0].AppliedSettingsText, Is.EqualTo(string.Format(Strings.Line_AppliedSettings, 0, 0, 300000, 400000, 1, 1743)));
        }

        [Test]
        public async Task ThreeAxisCharts_ShareIndexAxisRange()
        {
            var vm = Create();
            await vm.RunAsync();

            vm.Scale.Set("Index", new TpcVisualLogging.ViewModels.Scales.AxisRange(100, 200));

            Assert.That(vm.Charts.Skip(1).Select(c => c.XAxis.Range!.Value.Min), Is.All.EqualTo(100), "横軸は 3 段で共通（FR-036）");
        }

        [Test]
        public async Task PartialRange_UsesOnlyRangePoints()
        {
            var vm = Create();
            vm.RangeStartText = "101";
            vm.RangeEndText = "200";

            await vm.RunAsync();

            Assert.That(vm.Charts[0].Series[0].X.Length, Is.EqualTo(100));
            Assert.That(vm.Charts[1].Series.Single().EvenStartX, Is.EqualTo(101));
            Assert.That(vm.Charts[1].Series.Single().Y.Length, Is.EqualTo(100));
        }
    }
}
