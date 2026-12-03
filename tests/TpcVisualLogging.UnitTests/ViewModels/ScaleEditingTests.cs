using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Scales;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 目盛の操作（T155。ADR-019。User Story 4、FR-035、FR-036、FR-038）。
    /// 目盛はグラフの上のマウスで変え、変えた範囲は軸の名前ごとに目盛（ScaleState）に書き戻す。帯には「表示範囲を元に戻す」だけを置く。
    /// 目盛を変えても計算し直さない（FR-013）。
    /// </summary>
    [TestFixture]
    public class ScaleEditingTests
    {
        private static async Task<ServoResponseViewModel> Servo()
        {
            var vm = Create<ServoResponseViewModel>(ServoResponseModule.ModuleId, LoadSample("servosmpl1.csv"));
            vm.ControlCycleText = "4";
            await vm.RunAsync();
            return vm;
        }

        private static async Task<CircularityViewModel> Circle()
        {
            var vm = Create<CircularityViewModel>(CircularityModule.ModuleId, LoadSample("cirsmpl2.csv"));
            vm.RadiusText = "50000";
            vm.CenterXText = "750000";
            vm.CenterYText = "800000";
            await vm.RunAsync();
            return vm;
        }

        private static async Task<LinearityViewModel> Line()
        {
            var vm = Create<LinearityViewModel>(LinearityModule.ModuleId, LoadSample("linsmpl1.csv"));
            vm.StartXText = "0";
            vm.StartYText = "0";
            vm.EndXText = "300000";
            vm.EndYText = "400000";
            await vm.RunAsync();
            return vm;
        }

        private static Dictionary<string, AxisRange?> Ranges(params (string Axis, AxisRange? Range)[] ranges) =>
            ranges.ToDictionary(r => r.Axis, r => r.Range);

        [Test]
        public async Task MouseWriteBack_ChangesRange_WithoutRecalculating()
        {
            var vm = await Servo();
            var result = vm.Result;
            var analyzedAt = vm.LastAnalyzedAt;
            Assert.That(vm.Charts[0].XAxis.ScaleKey, Is.EqualTo(ServoResponseViewModel.AxisTime), "グラフの軸は目盛の名前を持つ（マウスで変えた範囲を書き戻すため。FR-035）");
            Assert.That(vm.Charts[0].YAxis.ScaleKey, Is.EqualTo(ServoResponseViewModel.AxisSpeed));

            vm.Scale.SetRanges(Ranges(
                (ServoResponseViewModel.AxisTime, new AxisRange(0, 1000)),
                (ServoResponseViewModel.AxisSpeed, new AxisRange(-5, 5))));

            Assert.That(vm.Charts[0].XAxis.Range, Is.EqualTo(new AxisRange(0, 1000)), "その範囲で描く");
            Assert.That(vm.Charts[0].YAxis.Range, Is.EqualTo(new AxisRange(-5, 5)));
            Assert.That(vm.Result, Is.SameAs(result), "目盛を変えても計算し直さない");
            Assert.That(vm.LastAnalyzedAt, Is.EqualTo(analyzedAt));
        }

        [Test]
        public async Task WriteBackOfOneAxis_LeavesTheOtherAxis()
        {
            var vm = await Servo();
            vm.Scale.SetRanges(Ranges((ServoResponseViewModel.AxisSpeed, new AxisRange(-5, 5))));

            // 軸の目盛の数字の上のホイールは、その軸の名前だけを書き戻す（FR-035）
            vm.Scale.SetRanges(Ranges((ServoResponseViewModel.AxisTime, new AxisRange(100, 200))));
            Assert.That(vm.Charts[0].XAxis.Range, Is.EqualTo(new AxisRange(100, 200)), "横だけを変える");
            Assert.That(vm.Charts[0].YAxis.Range, Is.EqualTo(new AxisRange(-5, 5)), "縦は変わらない");

            vm.Scale.SetRanges(Ranges((ServoResponseViewModel.AxisSpeed, new AxisRange(-1, 1))));
            Assert.That(vm.Charts[0].XAxis.Range, Is.EqualTo(new AxisRange(100, 200)), "縦だけを変えると、横は変わらない");
            Assert.That(vm.Charts[0].YAxis.Range, Is.EqualTo(new AxisRange(-1, 1)));
        }

        [Test]
        public void SetRanges_RaisesChangedOnce_AndResetAxesResetsOnlyThoseAxes()
        {
            var scale = new ScaleState();
            int changed = 0;
            scale.Changed += (_, __) => changed++;

            scale.SetRanges(Ranges(("X", new AxisRange(0, 1)), ("Y", new AxisRange(0, 2))));

            Assert.That(changed, Is.EqualTo(1), "ホイールやドラッグの 1 回で描き直しは 1 回");

            scale.ResetAxes("X");
            Assert.That(scale.Get("X"), Is.Null);
            Assert.That(scale.Get("Y"), Is.EqualTo(new AxisRange(0, 2)), "ダブルクリックしたグラフの軸だけを初めに戻す");
        }

        [Test]
        public async Task ResetScaleCommand_ReturnsAllAxesToInitialRange()
        {
            var vm = await Servo();
            vm.Scale.SetRanges(Ranges(
                (ServoResponseViewModel.AxisTime, new AxisRange(0, 1000)),
                (ServoResponseViewModel.AxisSpeed, new AxisRange(-5, 5))));
            var result = vm.Result;

            vm.ResetScaleCommand.Execute(null);

            Assert.That(vm.Scale.Get(ServoResponseViewModel.AxisTime), Is.Null, "「表示範囲を元に戻す」ですべての軸を初めに戻す（FR-035）");
            Assert.That(vm.Scale.Get(ServoResponseViewModel.AxisSpeed), Is.Null);
            Assert.That(vm.Charts[0].XAxis.Range, Is.Null, "サーボ応答精度の初めは自動の範囲");
            Assert.That(vm.Charts[0].YAxis.Range, Is.Null);
            Assert.That(vm.Result, Is.SameAs(result), "計算し直さない");
        }

        [Test]
        public async Task ResetScaleCommand_ReturnsCircleToInitialRange_AndKeepsDeviationScale()
        {
            var vm = await Circle();
            vm.DeviationScaleText = "20";
            vm.Scale.SetRanges(Ranges(
                (CircularityViewModel.AxisX, new AxisRange(-1000, 1000)),
                (CircularityViewModel.AxisY, new AxisRange(-1000, 1000))));

            vm.ResetScaleCommand.Execute(null);

            var initial = new AxisRange(-(50000 * 7.0 / 6), 50000 * 7.0 / 6);
            Assert.That(vm.Charts[0].XAxis.Range, Is.EqualTo(initial), "真円精度の初めは中心から ±7R/6（FR-026）");
            Assert.That(vm.Charts[0].YAxis.Range, Is.EqualTo(initial));
            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(20), "偏差スケールは解析の設定なので戻さない（ADR-019）");
        }

        [TestCase(50, 1, 100)]
        [TestCase(50, -1, 20)]
        [TestCase(20, -1, 10)]
        [TestCase(10, -1, 5)]
        [TestCase(1, -1, 0.5)]
        [TestCase(30, 1, 50)]
        [TestCase(30, -1, 20)]
        [TestCase(100, 2, 500)]
        public void DeviationScale_StepsBy125(double current, int steps, double expected)
        {
            Assert.That(ScaleState.StepDeviationScale(current, steps), Is.EqualTo(expected).Within(1e-12), "Ctrl + ホイールは 1・2・5 の刻み");
        }

        [Test]
        public async Task Linearity_IndexAxisIsSharedByThreeCharts_VerticalAxesArePerChart()
        {
            var vm = await Line();
            var l = vm.Charts.Single(c => c.Name == "L");
            var ex = vm.Charts.Single(c => c.Name == "Ex");
            var ey = vm.Charts.Single(c => c.Name == "Ey");

            Assert.That(new[] { l, ex, ey }.Select(c => c.XAxis.ScaleKey), Is.All.EqualTo(LinearityViewModel.AxisIndex),
                "L・Ex・Ey の横軸は 1 つの目盛の名前（どのグラフで変えても 3 つに効く。FR-036）");
            Assert.That(new[] { l, ex, ey }.Select(c => c.YAxis.ScaleKey), Is.EqualTo(new[]
            {
                LinearityViewModel.AxisL, LinearityViewModel.AxisEx, LinearityViewModel.AxisEy,
            }), "縦軸はグラフごと");

            // Ex のグラフの上でホイールを回したときの書き戻し（横と、Ex の縦）
            vm.Scale.SetRanges(Ranges(
                (LinearityViewModel.AxisIndex, new AxisRange(100, 200)),
                (LinearityViewModel.AxisEx, new AxisRange(-3, 3))));

            l = vm.Charts.Single(c => c.Name == "L");
            ex = vm.Charts.Single(c => c.Name == "Ex");
            ey = vm.Charts.Single(c => c.Name == "Ey");
            Assert.That(new[] { l, ex, ey }.Select(c => c.XAxis.Range), Is.All.EqualTo(new AxisRange(100, 200)), "横軸は 3 つで共通");
            Assert.That(ex.YAxis.Range, Is.EqualTo(new AxisRange(-3, 3)));
            Assert.That(l.YAxis.Range, Is.Null, "ほかのグラフの縦軸は変わらない");
            Assert.That(ey.YAxis.Range, Is.Null);
        }

        [Test]
        public async Task ScaleText_ShowsCurrentValuesIncludingAuto()
        {
            var vm = await Servo();
            Assert.That(vm.Charts[0].ScaleText, Does.Contain(Text.Get("Scale_Auto")), "自動の軸も今の目盛として出す（FR-038）");

            vm.Scale.SetRanges(Ranges((ServoResponseViewModel.AxisTime, new AxisRange(0, 1000))));

            Assert.That(vm.Charts[0].ScaleText, Does.Contain("1000").Or.Contain("1,000"), "グラフの隅に今の目盛の値");

            var circle = await Circle();
            Assert.That(circle.Charts[0].ScaleText, Does.Contain("58333"), "真円精度は初めの ±7R/6 を今の目盛として出す");
        }
    }
}
