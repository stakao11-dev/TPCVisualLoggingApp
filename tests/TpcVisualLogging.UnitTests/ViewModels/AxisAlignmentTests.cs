using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;
using static TpcVisualLogging.UnitTests.ViewModels.CompareTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 比べるときに横軸の起点を合わせる（T147。User Story 3 の受け入れ条件 8、9。FR-034a、FR-034b、ADR-018）。
    /// どちらも表示だけを変え、計算の結果は変えない（原則 II）。
    /// </summary>
    [TestFixture]
    public class AxisAlignmentTests
    {
        private static async Task<(AnalysisTabViewModel Tab, ServoResponseViewModel A, ServoResponseViewModel B)> TwoServos()
        {
            var (_, tabA, tabB) = await Compare(ServoResponseModule.ModuleId, "servosmpl1.csv", "servosmpl2.csv");
            var a = (ServoResponseViewModel)tabA.ViewModel;
            var b = (ServoResponseViewModel)tabB.ViewModel;
            a.ControlCycleText = "4";
            b.ControlCycleText = "4";
            await a.RunAsync();
            await b.RunAsync();
            return (tabA, a, b);
        }

        private static async Task<(AnalysisTabViewModel Tab, LinearityViewModel A, LinearityViewModel B)> TwoLines()
        {
            var (_, tabA, tabB) = await Compare(LinearityModule.ModuleId, "linsmpl1.csv", "linsmpl2.csv");
            var a = (LinearityViewModel)tabA.ViewModel;
            var b = (LinearityViewModel)tabB.ViewModel;
            a.StartXText = "0";
            a.StartYText = "0";
            a.EndXText = "300000";
            a.EndYText = "400000";
            a.RangeStartText = "101";
            b.StartXText = "0";
            b.StartYText = "0";
            b.EndXText = "-400000";
            b.EndYText = "-350000";
            b.RangeStartText = "201";
            await a.RunAsync();
            await b.RunAsync();
            return (tabA, a, b);
        }

        [Test]
        public async Task ServoOffset_ShiftsOnlyThatDataInOverlay()
        {
            var (tab, a, b) = await TwoServos();
            var c = tab.Comparison!;
            var speedBefore = b.Result!.Speed1;

            c.SecondaryOffsetText = "-12.5";

            Assert.That(c.SecondaryOffset, Is.EqualTo(-12.5));
            var series = c.Overlay.Charts.Single().Series;
            Assert.That(series[0].X[0], Is.EqualTo(a.Result!.TimeMs[0]), "主のデータは動かない");
            Assert.That(series[2].X[0], Is.EqualTo(b.Result!.TimeMs[0] - 12.5), "相手のデータだけが横にずれる（受け入れ条件 8）");
            Assert.That(series[2].EvenStartX, Is.EqualTo(-12.5));
            Assert.That(b.Result!.Speed1, Is.SameAs(speedBefore), "計算の結果は変わらない");
            Assert.That(c.Overlay.Charts.Single().AppliedSettingsText, Does.Contain("-12.5"), "グラフに出す設定にずらし量が出る（FR-016a）");
        }

        [Test]
        public async Task ServoOffset_AlsoWorksSideBySide()
        {
            var (tab, a, _) = await TwoServos();
            var c = tab.Comparison!;
            c.Mode = CompareMode.SideBySide;

            c.PrimaryOffsetText = "8";

            Assert.That(a.Charts[0].Series[0].X[0], Is.EqualTo(a.Result!.TimeMs[0] + 8));
            Assert.That(a.Charts[0].AppliedSettingsText, Does.Contain("8"));
            Assert.That(a.DisplayXOffset, Is.EqualTo(8));
        }

        [Test]
        public async Task InvalidOffset_IsNotApplied()
        {
            var (tab, a, _) = await TwoServos();
            var c = tab.Comparison!;

            c.PrimaryOffsetText = "abc";

            Assert.That(c.HasOffsetError, Is.True);
            Assert.That(c.PrimaryOffset, Is.EqualTo(0));
            Assert.That(a.DisplayXOffset, Is.EqualTo(0));
        }

        [Test]
        public async Task StopComparing_ClearsOffsets()
        {
            var (tab, a, b) = await TwoServos();
            tab.Comparison!.PrimaryOffsetText = "3";
            tab.Comparison.SecondaryOffsetText = "4";

            tab.StopComparing();

            Assert.That(a.DisplayXOffset, Is.EqualTo(0), "ずらし量は比べるときだけ");
            Assert.That(b.DisplayXOffset, Is.EqualTo(0));
            Assert.That(a.Charts[0].Series[0].X[0], Is.EqualTo(a.Result!.TimeMs[0]));
        }

        [Test]
        public async Task LinearityOffset_IsInPoints()
        {
            var (tab, a, b) = await TwoLines();
            var c = tab.Comparison!;

            c.SecondaryOffsetText = "-100";

            var l = c.Overlay.Charts.Single(ch => ch.Name == "L");
            Assert.That(l.Series[0].X[0], Is.EqualTo(101), "主は範囲の始まりの点の番号から");
            Assert.That(l.Series[1].X[0], Is.EqualTo(101), "相手は 201 から 100 点ずらして 101");
            Assert.That(a.SupportsXOffset && b.SupportsXOffset, Is.True);
            Assert.That(b.XOffsetUnit, Is.EqualTo(Text.Get("Compare_OffsetUnitPoints")));
        }

        [Test]
        public async Task RangeIndexAxis_AlignsRangeStarts()
        {
            var (tab, a, b) = await TwoLines();
            var c = tab.Comparison!;

            a.IndexAxis = IndexAxisMode.RangeIndex;

            Assert.That(b.IndexAxis, Is.EqualTo(IndexAxisMode.RangeIndex), "比べるときは 1 つの選択が両方に効く（目盛を共有）");
            var l = c.Overlay.Charts.Single(ch => ch.Name == "L");
            Assert.That(l.Series[0].X[0], Is.EqualTo(1), "範囲の始まりが 1（受け入れ条件 9）");
            Assert.That(l.Series[1].X[0], Is.EqualTo(1));
            Assert.That(l.XAxis.Label, Is.EqualTo(Text.Get("Line_AxisRangeIndex")));
            Assert.That(a.Result!.RangeStart, Is.EqualTo(101), "計算の結果（範囲）はそのまま。表示だけを変える");
            Assert.That(b.Result!.RangeStart, Is.EqualTo(201));
        }

        [Test]
        public async Task OffsetSteps_AreOnePointWide()
        {
            var (tab, a, b) = await TwoServos();
            var c = tab.Comparison!;

            c.SecondaryOffsetUpCommand.Execute(null);
            c.SecondaryOffsetUpCommand.Execute(null);
            c.StepSecondaryOffset(-10);

            Assert.That(b.XOffsetStep, Is.EqualTo(4), "サーボ応答精度の 1 刻みは、そのデータの制御周期（1 点ぶん。MVP の確認 #18）");
            Assert.That(c.SecondaryOffset, Is.EqualTo(-32));
            Assert.That(c.SecondaryOffsetText, Is.EqualTo(Text.FormatNumber(-32)), "マウスで変えた値も数値の入力欄に出る");
            Assert.That(c.PrimaryOffset, Is.EqualTo(0));

            c.PrimaryOffsetDownCommand.Execute(null);
            Assert.That(a.DisplayXOffset, Is.EqualTo(-4));
        }

        [Test]
        public async Task OffsetSteps_ForLinearityArePoints_AndDoNotAccumulateRoundingErrors()
        {
            var (tab, a, _) = await TwoLines();
            var c = tab.Comparison!;

            Assert.That(a.XOffsetStep, Is.EqualTo(1), "直線精度の 1 刻みは 1 点");
            c.PrimaryOffsetText = "0.1";
            for (int i = 0; i < 3; i++)
            {
                c.StepPrimaryOffset(1);
            }

            Assert.That(c.PrimaryOffset, Is.EqualTo(3.1), "小数の誤差を残さない");
        }

        [Test]
        public async Task OffsetWheel_Is10Steps_ShiftWheelAndButtonsAre1Step()
        {
            var (tab, a, b) = await TwoServos();
            var c = tab.Comparison!;
            Assert.That(ComparisonState.WheelOffsetSteps, Is.EqualTo(10), "ホイールは 10 刻み（FR-034a、ADR-019）");

            // ホイールを 1 段上へ（Shift なし）: 10 刻み = 10 点ぶん
            c.WheelPrimaryOffset(1, fine: false);
            Assert.That(c.PrimaryOffset, Is.EqualTo(40), "サーボ応答精度の 1 刻みは制御周期 4 ms なので、10 刻みは 40 ms");

            // Shift + ホイールを 1 段下へ: 1 刻み
            c.WheelPrimaryOffset(-1, fine: true);
            Assert.That(c.PrimaryOffset, Is.EqualTo(36), "Shift + ホイールは 1 刻み");

            // ▲▼ は 1 刻み
            c.PrimaryOffsetUpCommand.Execute(null);
            Assert.That(c.PrimaryOffset, Is.EqualTo(40), "▲ は 1 刻み");
            c.PrimaryOffsetDownCommand.Execute(null);
            Assert.That(c.PrimaryOffset, Is.EqualTo(36), "▼ は 1 刻み");

            c.WheelSecondaryOffset(-2, fine: false);
            Assert.That(c.SecondaryOffset, Is.EqualTo(-80), "右のずらし量も同じ。2 段で 20 刻み");
            Assert.That(a.Result, Is.Not.Null);
            Assert.That(b.DisplayXOffset, Is.EqualTo(-80));
        }

        [Test]
        public async Task OffsetWheel_ForLinearity_Is10Points()
        {
            var (tab, _, _) = await TwoLines();
            var c = tab.Comparison!;

            c.WheelSecondaryOffset(1, fine: false);
            Assert.That(c.SecondaryOffset, Is.EqualTo(10), "直線精度は 10 点");
            c.WheelSecondaryOffset(1, fine: true);
            Assert.That(c.SecondaryOffset, Is.EqualTo(11));
        }

        [Test]
        public async Task OffsetStep_FromInvalidText_StartsFromZero()
        {
            var (tab, _, _) = await TwoServos();
            var c = tab.Comparison!;
            c.SecondaryOffsetText = "abc";

            c.StepSecondaryOffset(1);

            Assert.That(c.SecondaryOffset, Is.EqualTo(4));
            Assert.That(c.HasOffsetError, Is.False);
        }

        [Test]
        public async Task RangeIndexAxis_WorksWithoutComparing()
        {
            var main = CreateMain();
            var tab = await OpenTab(main, LinearityModule.ModuleId, "linsmpl1.csv");
            var a = (LinearityViewModel)tab.ViewModel;
            a.RangeStartText = "11";
            await a.RunAsync();

            Assert.That(a.IndexAxis, Is.EqualTo(IndexAxisMode.PointNumber), "初めは点の番号（TPC-Excel と同じ）");
            Assert.That(a.Charts[1].Series[0].X[0], Is.EqualTo(11));

            a.IndexAxis = IndexAxisMode.RangeIndex;

            Assert.That(a.Charts[1].Series[0].X[0], Is.EqualTo(1));
            Assert.That(a.Charts[1].Series[0].EvenStartX, Is.EqualTo(1));
        }
    }
}
