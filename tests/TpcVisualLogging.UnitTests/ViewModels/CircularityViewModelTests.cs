using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Localization;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Charts;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>真円精度の ViewModel（T048。User Story 1 の受け入れ条件 3、8、FR-016a、FR-026、FR-027）。</summary>
    [TestFixture]
    public class CircularityViewModelTests
    {
        private static async Task<CircularityViewModel> RunCirsmpl2(double scale = 50)
        {
            var vm = Create<CircularityViewModel>(CircularityModule.ModuleId, LoadSample("cirsmpl2.csv"));
            vm.RadiusText = "50000";
            vm.CenterXText = "750000";
            vm.CenterYText = "800000";
            vm.DeviationScaleText = scale.ToString(System.Globalization.CultureInfo.CurrentCulture);
            await vm.RunAsync();
            return vm;
        }

        [Test]
        public async Task Run_BuildsCircleChart()
        {
            var vm = await RunCirsmpl2();

            var chart = vm.Charts.Single();
            Assert.That(chart.EqualAspect, Is.True, "縦横を同じ縮尺にする");
            Assert.That(chart.XAxis.ShowTickLabels, Is.False, "目盛の数値は出さない");
            Assert.That(chart.YAxis.ShowTickLabels, Is.False);
            Assert.That(chart.XAxis.Range!.Value.Min, Is.EqualTo(-50000 * 7.0 / 6));
            Assert.That(chart.XAxis.Range!.Value.Max, Is.EqualTo(50000 * 7.0 / 6));
            Assert.That(chart.YAxis.Range!.Value.Max, Is.EqualTo(50000 * 7.0 / 6));

            var names = chart.Series.Select(s => s.Name).ToList();
            Assert.That(names, Is.EqualTo(new[]
            {
                Strings.Circle_IdealCircle,
                string.Format(Strings.Circle_IdealMinus, 50),
                string.Format(Strings.Circle_IdealPlus, 50),
                Strings.Circle_Data,
                Strings.Circle_Start30,
                Strings.Circle_StartPoint,
            }));
            Assert.That(chart.Series[1].Style, Is.EqualTo(SeriesStyle.DashedLine));
            Assert.That(chart.Series[2].Style, Is.EqualTo(SeriesStyle.DashedLine));
            Assert.That(chart.Series[3].X.Length, Is.EqualTo(1415));
            Assert.That(chart.Series[4].X.Length, Is.EqualTo(410), "開始 30° の範囲");
            Assert.That(chart.Series[5].X.Length, Is.EqualTo(1));
            Assert.That(chart.Series[5].Style, Is.EqualTo(SeriesStyle.OpenCircle));

            // 破線の円は理想円 ± R/12
            Assert.That(Math.Sqrt(Math.Pow(chart.Series[2].X[10], 2) + Math.Pow(chart.Series[2].Y[10], 2)), Is.EqualTo(50000 + (50000.0 / 12)).Within(1e-6));
        }

        [Test]
        public async Task AppliedSettings_AreShownOnChart()
        {
            var vm = await RunCirsmpl2();

            Assert.That(vm.Charts.Single().AppliedSettingsText, Is.EqualTo(string.Format(Strings.Circle_AppliedSettings, 50000, 750000, 800000, 50)));
            Assert.That(Lines(vm.Charts.Single().Title), Is.EqualTo(new[] { Strings.Analysis_Circularity, Now.ToString("G"), "cirsmpl2.csv" }));
        }

        [Test]
        public async Task ChangingScale_RedrawsWithoutRecalculation()
        {
            var vm = await RunCirsmpl2(50);
            var before = vm.Charts.Single().Series[3].X[0];

            vm.DeviationScaleText = "20";

            Assert.That(vm.IsInputDifferentFromApplied, Is.False, "偏差スケールは目盛（計算し直さない。FR-027）");
            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(20));
            Assert.That(vm.Charts.Single().Series[3].X[0], Is.Not.EqualTo(before), "ずれの拡大だけを描き直す");
            Assert.That(vm.Charts.Single().Series[1].Name, Is.EqualTo(string.Format(Strings.Circle_IdealMinus, 20)));
        }

        [Test]
        public async Task InvalidScale_IsRejectedAndKeepsPrevious()
        {
            var vm = await RunCirsmpl2(50);

            vm.DeviationScaleText = "0";

            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(50));
            Assert.That(vm.DeviationScaleMessages.Single(), Is.EqualTo(string.Format(Strings.Error_MustBePositive, Strings.Field_DeviationScale)));
        }

        [Test]
        public async Task ChangingRadius_MarksDifference()
        {
            var vm = await RunCirsmpl2();

            vm.RadiusText = "40000";

            Assert.That(vm.IsInputDifferentFromApplied, Is.True);
            Assert.That(vm.Charts.Single().AppliedSettingsText, Does.Contain("50000"), "グラフは計算に使った設定のまま");
        }
    }
}
