using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;
using static TpcVisualLogging.UnitTests.ViewModels.CompareTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 真円精度の偏差スケール（T156。FR-022、FR-027、ADR-019）。
    /// 偏差スケールは装置の要求精度から利用者が決める、解析の設定の 1 つ。初めは半径 ÷ 1000、「データに合わせる」は押したときだけ。
    /// 変えたらすぐ、ずれの拡大だけを描き直す（計算し直さない）。
    /// </summary>
    [TestFixture]
    public class DeviationScaleTests
    {
        private static CircularityViewModel NewCircle(string file = "cirsmpl2.csv") =>
            Create<CircularityViewModel>(CircularityModule.ModuleId, LoadSample(file));

        private static async Task<CircularityViewModel> RunCirsmpl2()
        {
            var vm = NewCircle();
            vm.RadiusText = "50000";
            vm.CenterXText = "750000";
            vm.CenterYText = "800000";
            await vm.RunAsync();
            Assert.That(vm.HasApplied, Is.True);
            return vm;
        }

        /// <summary>計算の結果の、すべての点のずれ |r − R| の最大値（テストの中で求める）。</summary>
        private static double MaxDeviation(CircularityViewModel vm) =>
            vm.Result!.Distance.Max(d => Math.Abs(d - vm.AppliedSettings!.Radius));

        private static bool IsOn125(double value)
        {
            double mantissa = value / Math.Pow(10, Math.Floor(Math.Log10(value)));
            return new[] { 1.0, 2.0, 5.0 }.Any(m => Math.Abs(mantissa - m) < 1e-9);
        }

        [Test]
        public void Initially_DeviationScaleIsEmpty()
        {
            var vm = NewCircle();

            Assert.That(vm.DeviationScaleText, Is.Empty, "半径が空なら空（固定の 50 は入れない）");
            Assert.That(vm.Scale.DeviationScale, Is.Null);
            Assert.That(vm.DeviationScaleMessages, Is.Empty, "空は誤りとして出さない");
        }

        [TestCase("30000", "30")]
        [TestCase("50000", "50")]
        [TestCase("12345", "12.345")]
        public void EnteringRadius_SetsRadiusOver1000(string radius, string expected)
        {
            var vm = NewCircle();

            vm.RadiusText = radius;

            Assert.That(vm.DeviationScaleText, Is.EqualTo(Text.FormatNumber(double.Parse(expected, System.Globalization.CultureInfo.InvariantCulture))),
                "半径 ÷ 1000（1・2・5 の刻みにはそろえない）");
            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(double.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)).Within(1e-12));
        }

        [Test]
        public void ChangingRadius_FollowsUntilUserEntersScale()
        {
            var vm = NewCircle();
            vm.RadiusText = "30000";
            vm.RadiusText = "40000";
            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(40), "利用者が入れていなければ、半径に合わせて入れ直す");

            vm.DeviationScaleText = "20";
            vm.RadiusText = "50000";

            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(20), "利用者が入れたあとは、半径を変えても上書きしない");
            Assert.That(vm.DeviationScaleText, Is.EqualTo("20"), "入れた値のまま");
        }

        [Test]
        public void ClearingRadius_ClearsSuggestedScale()
        {
            var vm = NewCircle();
            vm.RadiusText = "30000";

            vm.RadiusText = string.Empty;
            Assert.That(vm.DeviationScaleText, Is.Empty, "半径が空なら空");
            Assert.That(vm.Scale.DeviationScale, Is.Null);

            vm.RadiusText = "abc";
            Assert.That(vm.DeviationScaleText, Is.Empty, "半径が数値でなければ入れない");
        }

        [Test]
        public void ClearingScale_FollowsRadiusAgain()
        {
            var vm = NewCircle();
            vm.RadiusText = "30000";
            vm.DeviationScaleText = "20";

            vm.DeviationScaleText = string.Empty;
            Assert.That(vm.DeviationScaleMessages, Is.Empty, "空にするのは誤りではない");

            vm.RadiusText = "40000";
            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(40), "空にしたら、利用者がまだ入れていないのと同じ扱い");
        }

        [Test]
        public void ScaleChangedByMouse_CountsAsUserEntered()
        {
            var vm = NewCircle();
            vm.RadiusText = "30000";

            // Ctrl + ホイール（ChartView が目盛の偏差スケールを変える）
            vm.Scale.DeviationScale = ScaleState.StepDeviationScale(vm.Scale.DeviationScale!.Value, 1);
            Assert.That(vm.DeviationScaleText, Is.EqualTo(Text.FormatNumber(50)), "マウスで変えた偏差スケールが入力欄に出る");

            vm.RadiusText = "40000";
            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(50), "マウスで決めた値も、半径で上書きしない");
        }

        [Test]
        public async Task ChangingScale_RedrawsWithoutRecalculating()
        {
            var vm = await RunCirsmpl2();
            var result = vm.Result;
            var analyzedAt = vm.LastAnalyzedAt;
            var before = vm.Charts[0].Series[3].X[0];

            vm.DeviationScaleText = "20";

            Assert.That(vm.Result, Is.SameAs(result), "計算し直さない（FR-027）");
            Assert.That(vm.LastAnalyzedAt, Is.EqualTo(analyzedAt));
            Assert.That(vm.IsInputDifferentFromApplied, Is.False, "「解析」を押さなくてよい（入力欄の違いの印を付けない）");
            Assert.That(vm.Charts[0].Series[3].X[0], Is.Not.EqualTo(before), "ずれの拡大だけを描き直す");
            Assert.That(vm.Charts[0].AppliedSettingsText, Does.Contain("20"));
        }

        [Test]
        public async Task EmptyScale_DrawsWithRadiusOver1000()
        {
            var vm = await RunCirsmpl2();
            vm.DeviationScaleText = "20";

            vm.DeviationScaleText = string.Empty;

            Assert.That(vm.Charts[0].Series[1].Name, Is.EqualTo(Text.Format("Circle_IdealMinus", 50.0)), "空のときは計算に使った半径 ÷ 1000 で描く");
        }

        [TestCase(13, 20)]
        [TestCase(20, 20)]
        [TestCase(20.000001, 50)]
        [TestCase(51, 100)]
        [TestCase(7, 10)]
        [TestCase(0.3, 0.5)]
        [TestCase(1.5, 2)]
        public void CeilTo125(double value, double expected)
        {
            Assert.That(ScaleState.CeilTo125(value), Is.EqualTo(expected).Within(1e-12), "1・2・5 の刻みで切り上げる");
        }

        [Test]
        public void FitDeviationScale_NeedsAnalysis()
        {
            var vm = NewCircle();
            vm.RadiusText = "50000";

            Assert.That(vm.FitDeviationScaleCommand.CanExecute(null), Is.False, "まだ「解析」を押していなければ押せない");
        }

        [Test]
        public async Task FitDeviationScale_IsSmallest125ValueThatContainsAllPoints()
        {
            var vm = await RunCirsmpl2();
            var result = vm.Result;
            double max = MaxDeviation(vm);
            Assert.That(vm.FitDeviationScaleCommand.CanExecute(null), Is.True);

            vm.FitDeviationScaleCommand.Execute(null);

            double fitted = vm.Scale.DeviationScale!.Value;
            Assert.That(IsOn125(fitted), Is.True, $"1・2・5 の刻みの値（{fitted}）");
            Assert.That(fitted, Is.GreaterThanOrEqualTo(max), "すべての点が破線の内側に入る");
            Assert.That(ScaleState.StepDeviationScale(fitted, -1), Is.LessThan(max), "その中で最小の値");
            Assert.That(vm.DeviationScaleText, Is.EqualTo(Text.FormatNumber(fitted)));
            Assert.That(vm.Result, Is.SameAs(result), "計算し直さない");

            vm.RadiusText = "40000";
            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(fitted), "「データに合わせる」で決めた値も、半径で上書きしない");
        }

        [Test]
        public async Task FitDeviationScale_ChangesOnlyWhenPressed()
        {
            var vm = await RunCirsmpl2();
            vm.DeviationScaleText = "1";

            await vm.RunAsync();

            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(1), "解析しただけでは偏差スケールを変えない（要求精度から決めた値）");
        }

        [Test]
        public async Task FitDeviationScale_WhenComparing_ContainsBothData()
        {
            var (_, tabA, tabB) = await Compare(CircularityModule.ModuleId, "cirsmpl1.csv", "cirsmpl2.csv");
            var a = (CircularityViewModel)tabA.ViewModel;
            var b = (CircularityViewModel)tabB.ViewModel;
            a.RadiusText = "50000";
            a.CenterXText = "-210000";
            a.CenterYText = "400000";
            b.RadiusText = "50000";
            b.CenterXText = "750000";
            b.CenterYText = "800000";
            await a.RunAsync();
            await b.RunAsync();
            double max = Math.Max(MaxDeviation(a), MaxDeviation(b));
            Assume.That(Math.Abs(MaxDeviation(a) - MaxDeviation(b)), Is.GreaterThan(0), "2 つのデータのずれが違う組で確かめる");

            // 帯の「右」で押しても同じ（目盛は共通。FR-033）
            b.FitDeviationScaleCommand.Execute(null);

            double fitted = a.Scale.DeviationScale!.Value;
            Assert.That(b.Scale.DeviationScale, Is.EqualTo(fitted), "目盛は共通");
            Assert.That(fitted, Is.GreaterThanOrEqualTo(max), "2 つのデータの両方が収まる");
            Assert.That(ScaleState.StepDeviationScale(fitted, -1), Is.LessThan(max));
            Assert.That(fitted, Is.EqualTo(ScaleState.CeilTo125(max)).Within(1e-12));
        }

        [Test]
        public async Task FitDeviationScale_AfterComparingStops_UsesOwnDataOnly()
        {
            var (_, tabA, tabB) = await Compare(CircularityModule.ModuleId, "cirsmpl1.csv", "cirsmpl2.csv");
            var a = (CircularityViewModel)tabA.ViewModel;
            var b = (CircularityViewModel)tabB.ViewModel;
            a.RadiusText = "50000";
            a.CenterXText = "-210000";
            a.CenterYText = "400000";
            b.RadiusText = "50000";
            b.CenterXText = "750000";
            b.CenterYText = "800000";
            await a.RunAsync();
            await b.RunAsync();

            tabA.StopComparingCommand.Execute(null);
            Assert.That(tabA.IsComparing, Is.False);
            a.FitDeviationScaleCommand.Execute(null);

            Assert.That(a.Scale.DeviationScale, Is.EqualTo(ScaleState.CeilTo125(MaxDeviation(a))).Within(1e-12), "比べていなければ自分のデータだけ");
        }
    }
}
