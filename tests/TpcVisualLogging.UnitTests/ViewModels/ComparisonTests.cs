using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;
using static TpcVisualLogging.UnitTests.ViewModels.CompareTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 比べる（T079、T146。User Story 3 の受け入れ条件 1〜3、7、10。FR-032〜FR-034、ADR-008、ADR-018、spec の Edge Cases）。
    /// 比べる相手は、同じ解析でデータを読み込んだほかのタブから選ぶ。
    /// </summary>
    [TestFixture]
    public class ComparisonTests
    {
        /// <summary>真円精度のタブを 2 つ比べ、両方を V11 の入力値で解析する。</summary>
        private static async Task<(AnalysisTabViewModel TabA, AnalysisTabViewModel TabB, CircularityViewModel A, CircularityViewModel B)> TwoCircles(
            double radiusB = 50000)
        {
            var (_, tabA, tabB) = await Compare(CircularityModule.ModuleId, "cirsmpl1.csv", "cirsmpl2.csv");
            var a = (CircularityViewModel)tabA.ViewModel;
            var b = (CircularityViewModel)tabB.ViewModel;
            a.RadiusText = "50000";
            a.CenterXText = "-210000";
            a.CenterYText = "400000";
            b.RadiusText = radiusB.ToString(System.Globalization.CultureInfo.InvariantCulture);
            b.CenterXText = "750000";
            b.CenterYText = "800000";
            await a.RunAsync();
            await b.RunAsync();
            Assert.That(a.HasApplied && b.HasApplied, Is.True);
            return (tabA, tabB, a, b);
        }

        [Test]
        public async Task PartnerCandidates_AreOtherTabsOfSameAnalysisWithData()
        {
            var main = CreateMain();
            var a = await OpenTab(main, CircularityModule.ModuleId, "cirsmpl1.csv");
            Assert.That(a.PartnerCandidates, Is.Empty);
            Assert.That(a.HasNoPartnerCandidates, Is.True, "候補がなければ、ほかのタブで CSV を開くよう知らせる（spec の Edge Cases）");

            var empty = main.OpenAnalysis(CircularityModule.ModuleId);
            var other = await OpenTab(main, LinearityModule.ModuleId, "linsmpl1.csv");
            var b = await OpenTab(main, CircularityModule.ModuleId, "cirsmpl2.csv");

            Assert.That(a.PartnerCandidates, Is.EqualTo(new[] { b }), "同じ解析で、データがあり、自分でないタブ");
            Assert.That(a.HasNoPartnerCandidates, Is.False);
            Assert.That(empty.PartnerCandidates, Is.Empty, "データのないタブからは比べない");
            Assert.That(other.PartnerCandidates, Is.Empty);
        }

        [Test]
        public async Task SelectingPartner_StartsComparisonWithThatTab()
        {
            var (_, a, b) = await Compare(CircularityModule.ModuleId, "cirsmpl1.csv", "cirsmpl2.csv");

            var c = a.Comparison!;
            Assert.That(c.Primary, Is.SameAs(a.ViewModel));
            Assert.That(c.Secondary, Is.SameAs(b.ViewModel), "相手はほかのタブの解析そのもの（作らない。ADR-018）");
            Assert.That(b.ComparedBy, Is.SameAs(a));
            Assert.That(b.IsComparing, Is.False, "相手のタブは主ではない");
            Assert.That(a.Header, Does.Contain("cirsmpl1.csv").And.Contain("⇔").And.Contain("cirsmpl2.csv"), "見出しに相手のファイル名");
            Assert.That(c.Mode, Is.EqualTo(CompareMode.Overlay), "重ねられるなら重ねるで始める（FR-032）");
        }

        [Test]
        public async Task StartsSideBySide_WhenOverlayIsNotPossible()
        {
            var main = CreateMain();
            var a = await OpenTab(main, CircularityModule.ModuleId, "cirsmpl1.csv");
            var b = await OpenTab(main, CircularityModule.ModuleId, "cirsmpl2.csv");
            var ca = (CircularityViewModel)a.ViewModel;
            var cb = (CircularityViewModel)b.ViewModel;
            ca.RadiusText = "50000";
            ca.CenterXText = "-210000";
            ca.CenterYText = "400000";
            cb.RadiusText = "40000";
            cb.CenterXText = "750000";
            cb.CenterYText = "800000";
            await ca.RunAsync();
            await cb.RunAsync();
            Assert.That(ca.HasApplied && cb.HasApplied, Is.True);

            a.SelectedPartner = b;

            Assert.That(a.Comparison!.Mode, Is.EqualTo(CompareMode.SideBySide), "重ねられなければ並べるで始める");
        }

        [Test]
        public async Task OneTabCanBeInOnlyOnePair()
        {
            var main = CreateMain();
            var a = await OpenTab(main, ServoResponseModule.ModuleId, "servosmpl1.csv");
            var b = await OpenTab(main, ServoResponseModule.ModuleId, "servosmpl2.csv");
            var c = await OpenTab(main, ServoResponseModule.ModuleId, "servosmpl3.csv");

            a.SelectedPartner = b;

            Assert.That(c.PartnerCandidates, Is.Empty, "比べている組のタブは、ほかのタブの候補に出さない");
            Assert.That(b.PartnerCandidates, Is.Empty, "相手になっているタブからは比べない");
            Assert.That(a.PartnerCandidates, Is.Empty, "比べている主のタブも新しい相手を選ばない（やめてから選ぶ）");
            Assert.Throws<System.InvalidOperationException>(() => c.StartComparison(b));
        }

        [Test]
        public async Task ScaleIsShared_AndChangingItChangesBothCharts()
        {
            var (tabA, _, a, b) = await TwoCircles();
            tabA.Comparison!.Mode = CompareMode.SideBySide;

            Assert.That(b.Scale, Is.SameAs(a.Scale), "目盛は 1 つだけ（FR-033）");

            a.Scale.Set(CircularityViewModel.AxisX, new AxisRange(-100000, 100000));

            Assert.That(a.Charts[0].XAxis.Range, Is.EqualTo(new AxisRange(-100000, 100000)));
            Assert.That(b.Charts[0].XAxis.Range, Is.EqualTo(new AxisRange(-100000, 100000)), "一方で目盛を変えると両方が変わる（受け入れ条件 2）");

            a.DeviationScaleText = "20";
            Assert.That(b.Scale.DeviationScale, Is.EqualTo(20));
            Assert.That(b.Charts[0].AppliedSettingsText, Does.Contain("20"));
        }

        [Test]
        public void ThereIsNoSettingToUnlinkScales()
        {
            // 目盛をそろえない設定は置かない（FR-033）
            var names = typeof(ComparisonState).GetProperties().Select(p => p.Name)
                .Concat(typeof(AnalysisTabViewModel).GetProperties().Select(p => p.Name));
            Assert.That(names.Any(n => n.Contains("Link") || n.Contains("Sync") || n.Contains("Independent")), Is.False);
        }

        [Test]
        public async Task StopComparing_RestoresPartnerScale()
        {
            var main = CreateMain();
            var a = await OpenTab(main, CircularityModule.ModuleId, "cirsmpl1.csv");
            var b = await OpenTab(main, CircularityModule.ModuleId, "cirsmpl2.csv");
            var ownScale = b.ViewModel.Scale;
            ownScale.Set(CircularityViewModel.AxisX, new AxisRange(-5, 5));

            a.SelectedPartner = b;
            Assert.That(b.ViewModel.Scale, Is.SameAs(a.ViewModel.Scale), "比べている間は、相手のタブも主の目盛を使う");

            a.StopComparingCommand.Execute(null);

            Assert.That(a.IsComparing, Is.False, "比べるのをやめると元の解析の画面に戻る（受け入れ条件 7）");
            Assert.That(b.ComparedBy, Is.Null);
            Assert.That(b.ViewModel.Scale, Is.SameAs(ownScale), "相手のタブは比べる前の目盛に戻る（FR-033）");
            Assert.That(b.ViewModel.Scale.Get(CircularityViewModel.AxisX), Is.EqualTo(new AxisRange(-5, 5)));
            Assert.That(a.Header, Does.Not.Contain("⇔"));
            Assert.That(a.PartnerCandidates, Is.EqualTo(new[] { b }), "やめたら、また相手に選べる");
        }

        [Test]
        public async Task BandShowsLeftOrRight_AndRightIsPartnerItself()
        {
            var (tabA, tabB, a, b) = await TwoCircles();
            var c = tabA.Comparison!;

            Assert.That(c.IsLeftShown, Is.True, "初めは左（主）");
            Assert.That(tabA.BandViewModel, Is.SameAs(a));

            c.IsRightShown = true;

            Assert.That(tabA.BandViewModel, Is.SameAs(b), "帯の「右」は相手のタブの解析（FR-034）");
            ((CircularityViewModel)tabA.BandViewModel).CenterXText = "1";
            Assert.That(((CircularityViewModel)tabB.ViewModel).CenterXText, Is.EqualTo("1"), "どちらで直しても同じ設定が変わる");
        }

        [Test]
        public async Task SettingsAreSeparateForEachSide()
        {
            var (_, _, a, b) = await TwoCircles();

            Assert.That(a.AppliedSettings!.CenterX, Is.EqualTo(-210000));
            Assert.That(b.AppliedSettings!.CenterX, Is.EqualTo(750000), "解析の設定は左右で別に持つ（FR-034）");
            Assert.That(a.Charts[0].Title, Does.Contain("cirsmpl1.csv"));
            Assert.That(b.Charts[0].Title, Does.Contain("cirsmpl2.csv"));
        }

        [Test]
        public async Task SideBySide_AutoAxesCoverBothDatasets()
        {
            var (_, tabA, tabB) = await Compare(ServoResponseModule.ModuleId, "servosmpl3.csv", "servosmpl2.csv");
            tabA.Comparison!.Mode = CompareMode.SideBySide;
            var a = (ServoResponseViewModel)tabA.ViewModel;
            var b = (ServoResponseViewModel)tabB.ViewModel;
            a.ControlCycleText = "4";
            b.ControlCycleText = "4";
            await a.RunAsync();
            await b.RunAsync();

            var xa = a.Charts[0].XAxis.Range!.Value;
            Assert.That(xa, Is.EqualTo(b.Charts[0].XAxis.Range!.Value), "左右で同じ範囲（spec の Edge Cases）");
            Assert.That(xa.Max, Is.GreaterThanOrEqualTo(b.Result!.TimeMs.Last()), "長いほうのデータが入る");
            Assert.That(a.Charts[0].YAxis.Range, Is.EqualTo(b.Charts[0].YAxis.Range));
            Assert.That(a.OwnCharts[0].XAxis.Range, Is.Null, "相手とそろえる前のグラフは自動のまま");
        }

        [Test]
        public async Task SideBySide_CircleDefaultRangesAreUnited()
        {
            var (tabA, _, a, b) = await TwoCircles(radiusB: 40000);

            Assert.That(tabA.Comparison!.Mode, Is.EqualTo(CompareMode.SideBySide));
            var expected = new AxisRange(-(50000.0 * 7 / 6), 50000.0 * 7 / 6);
            Assert.That(a.Charts[0].XAxis.Range, Is.EqualTo(expected), "半径の大きいほうの ±7R/6 が両方に入る");
            Assert.That(b.Charts[0].XAxis.Range, Is.EqualTo(expected));
        }

        [Test]
        public async Task ClosingPartnerTab_StopsAndNotifies()
        {
            var (main, a, b) = await Compare(LinearityModule.ModuleId, "linsmpl1.csv", "linsmpl2.csv");

            main.Host.Close(b);

            Assert.That(a.IsComparing, Is.False, "相手のタブを閉じたら比べるのをやめる（受け入れ条件 10）");
            Assert.That(a.CompareNotice, Does.Contain("linsmpl2.csv"), "そのことを知らせる");
        }

        [Test]
        public async Task ClosingPrimaryTab_StopsAndRestoresPartner()
        {
            var (main, a, b) = await Compare(LinearityModule.ModuleId, "linsmpl1.csv", "linsmpl2.csv");
            var partnerScaleBefore = b.ViewModel.Scale;

            main.Host.Close(a);

            Assert.That(b.ComparedBy, Is.Null);
            Assert.That(b.ViewModel.Scale, Is.Not.SameAs(a.ViewModel.Scale), "主のタブを閉じたら、相手のタブは自分の目盛に戻る");
            Assert.That(partnerScaleBefore, Is.SameAs(a.ViewModel.Scale));
        }

        [Test]
        public async Task ReplacingPartnerData_StopsAndNotifies()
        {
            var (main, a, b) = await Compare(LinearityModule.ModuleId, "linsmpl1.csv", "linsmpl2.csv");

            main.Host.SelectedTab = b;
            Assert.That(await main.OpenCsvAsync(Sample("linsmpl1.csv")), Is.True);

            Assert.That(a.IsComparing, Is.False, "相手のタブのデータを置き換えたら比べるのをやめる（受け入れ条件 10）");
            Assert.That(a.CompareNotice, Is.Not.Empty);
        }

        [Test]
        public async Task ServoDisplayOptionsFollowPrimary()
        {
            var (_, tabA, tabB) = await Compare(ServoResponseModule.ModuleId, "servosmpl1.csv", "servosmpl2.csv");
            var a = (ServoResponseViewModel)tabA.ViewModel;
            var b = (ServoResponseViewModel)tabB.ViewModel;

            a.Series2Visible = false;

            Assert.That(b.Series2Visible, Is.False, "列の表示・非表示は帯に 1 つだけで、両方に効く");
        }

        [Test]
        public async Task SplitLayout_IsKeptPerTabAndAnalysis()
        {
            var (_, a, b) = await Compare(LinearityModule.ModuleId, "linsmpl1.csv", "linsmpl2.csv");

            a.ViewModel.SplitLayout["Linearity.Columns"] = new[] { 300.0, 0, 700 };
            a.SplitLayout["Compare.SideBySide"] = new[] { 1.0, 0, 2 };

            Assert.That(a.ViewModel, Is.InstanceOf<ILayoutMemory>(), "グラフの境界の位置を、タブを切り替えても残せる（MVP の確認 #22）");
            Assert.That(b.ViewModel.SplitLayout, Is.Empty, "解析ごとに別に持つ");
            Assert.That(a.Comparison!.Overlay, Is.InstanceOf<ILayoutMemory>());
            Assert.That(a.SplitLayout["Compare.SideBySide"], Is.EqualTo(new[] { 1.0, 0, 2 }));
        }

        [Test]
        public async Task OffsetIsOnlyForTimeOrIndexAnalyses()
        {
            var (_, servo, _) = await Compare(ServoResponseModule.ModuleId, "servosmpl1.csv", "servosmpl2.csv");
            var (_, circle, _) = await Compare(CircularityModule.ModuleId, "cirsmpl1.csv", "cirsmpl2.csv");

            Assert.That(servo.ViewModel.SupportsXOffset, Is.True);
            Assert.That(servo.ViewModel.XOffsetUnit, Is.EqualTo(Text.Get("Compare_OffsetUnitMs")));
            Assert.That(circle.ViewModel.SupportsXOffset, Is.False, "真円精度は角度と距離で描くので、ずらし量は要らない");
        }
    }
}
