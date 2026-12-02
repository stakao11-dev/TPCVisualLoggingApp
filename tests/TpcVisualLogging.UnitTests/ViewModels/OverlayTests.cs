using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 重ねる（T080。User Story 3 の受け入れ条件 4〜6。FR-032）。
    /// </summary>
    [TestFixture]
    public class OverlayTests
    {
        private static async Task<AnalysisTabViewModel> Open(string moduleId, string first, string second)
        {
            var (_, a, _) = await CompareTestHelper.Compare(moduleId, first, second);
            return a;
        }

        private static AnalysisViewModelBase Partner(AnalysisTabViewModel tab) => tab.Comparison!.Secondary;

        private static async Task<(AnalysisTabViewModel Tab, CircularityViewModel A, CircularityViewModel B)> Circles(double radiusB)
        {
            var tab = await Open(CircularityModule.ModuleId, "cirsmpl1.csv", "cirsmpl2.csv");
            var a = (CircularityViewModel)tab.ViewModel;
            var b = (CircularityViewModel)Partner(tab);
            a.RadiusText = "50000";
            a.CenterXText = "-210000";
            a.CenterYText = "400000";
            b.RadiusText = radiusB.ToString(System.Globalization.CultureInfo.InvariantCulture);
            b.CenterXText = "750000";
            b.CenterYText = "800000";
            await a.RunAsync();
            await b.RunAsync();
            return (tab, a, b);
        }

        [Test]
        public async Task Linearity_OverlayHasBothDatasetsWithFileNamesAndDistinctStyles()
        {
            var tab = await Open(LinearityModule.ModuleId, "linsmpl1.csv", "linsmpl2.csv");
            var a = (LinearityViewModel)tab.ViewModel;
            var b = (LinearityViewModel)Partner(tab);
            a.StartXText = "0";
            a.StartYText = "0";
            a.EndXText = "300000";
            a.EndYText = "400000";
            b.StartXText = "0";
            b.StartYText = "0";
            b.EndXText = "-400000";
            b.EndYText = "-350000";
            await a.RunAsync();
            await b.RunAsync();

            tab.Comparison!.Mode = CompareMode.Overlay;

            var charts = tab.Comparison.Overlay.Charts;
            Assert.That(tab.Comparison.Overlay.HasApplied, Is.True);
            Assert.That(charts.Select(c => c.Name), Is.EqualTo(new[] { "Locus", "L", "Ex", "Ey" }), "解析の画面と同じ 4 つのグラフ");
            var l = charts[1];
            Assert.That(l.Series, Has.Count.EqualTo(2));
            Assert.That(l.Series[0].Name, Does.Contain("linsmpl1.csv"), "凡例にファイル名（受け入れ条件 4）");
            Assert.That(l.Series[1].Name, Does.Contain("linsmpl2.csv"));
            Assert.That(l.Series[0].ColorIndex, Is.Not.EqualTo(l.Series[1].ColorIndex), "見分けのつく描き方");
            Assert.That(l.Series.All(x => x.Style == SeriesStyle.Line), Is.True, "L・Ex・Ey は変化を見るので 2 つとも実線（MVP の確認 #19、#20）");
            Assert.That(l.Series[0].LineWidth, Is.GreaterThan(l.Series[1].LineWidth), "下に描く 1 つ目を太く、2 つ目を細くして両方を見えるようにする");
            var ideal = charts[0].Series.Where(x => x.Name.Contains(Text.Get("Line_IdealLine"))).ToList();
            Assert.That(ideal.All(x => x.Style == SeriesStyle.Line), Is.True, "理想直線は 2 つとも実線（#19）");
            Assert.That(ideal[0].ColorIndex, Is.Not.EqualTo(ideal[1].ColorIndex));
            Assert.That(ideal[0].LineWidth, Is.GreaterThan(ideal[1].LineWidth));
            var points = charts[0].Series.Where(x => x.Name.Contains(Text.Get("Line_SamplingData"))).ToList();
            Assert.That(points.All(x => x.Style == SeriesStyle.Points), Is.True, "サンプリングデータは点（#20）");
            Assert.That(ideal.Select(x => x.ColorIndex).Intersect(points.Select(x => x.ColorIndex)), Is.Empty, "理想直線はサンプリングデータと違う色");
            Assert.That(l.Series[0].Y, Is.EqualTo(a.Result!.L));
            Assert.That(l.Series[1].Y, Is.EqualTo(b.Result!.L));
            Assert.That(charts[0].Series.Count(s => s.Name.Contains(Text.Get("Line_IdealLine"))), Is.EqualTo(2), "基準直線はデータごと");
            Assert.That(l.AppliedSettingsText, Does.Contain("linsmpl1.csv").And.Contain("linsmpl2.csv"), "データごとの設定を出す（FR-016a）");
        }

        [Test]
        public async Task Servo_OverlayHasFourSeries()
        {
            var tab = await Open(ServoResponseModule.ModuleId, "servosmpl1.csv", "servosmpl2.csv");
            var a = (ServoResponseViewModel)tab.ViewModel;
            var b = (ServoResponseViewModel)Partner(tab);
            a.ControlCycleText = "4";
            b.ControlCycleText = "4";
            await a.RunAsync();
            await b.RunAsync();

            tab.Comparison!.Mode = CompareMode.Overlay;

            var main = tab.Comparison.Overlay.Charts.Single();
            Assert.That(main.Series, Has.Count.EqualTo(4));
            Assert.That(main.Series.Select(s => s.ColorIndex).Distinct().Count(), Is.EqualTo(4));
            Assert.That(main.Series.Take(2).All(s => s.Name.StartsWith("servosmpl1.csv", System.StringComparison.Ordinal)), Is.True);
            Assert.That(main.Series.Skip(2).All(s => s.Name.StartsWith("servosmpl2.csv", System.StringComparison.Ordinal)), Is.True);
            Assert.That(main.Series.All(s => s.Style == SeriesStyle.Line), Is.True, "速度の変化を見るので 4 本とも実線（MVP の確認 #19、#20）");
            Assert.That(main.Series[0].LineWidth, Is.GreaterThan(main.Series[2].LineWidth), "1 つ目を太く、2 つ目を細く");
            Assert.That(main.Title, Does.Contain("servosmpl1.csv").And.Contain("servosmpl2.csv"));

            a.Series1Visible = false;
            var rebuilt = tab.Comparison.Overlay.Charts.Single();
            Assert.That(rebuilt.Series.Where(s => s.Name.EndsWith(Text.Get("Slot_Series1"), System.StringComparison.Ordinal)).All(s => !s.Visible), Is.True,
                "列の表示・非表示は重ねたグラフの両方のデータに効く");
        }

        [Test]
        public async Task Circularity_SameRadius_CanOverlayWithOneIdealCircle()
        {
            var (tab, _, _) = await Circles(50000);
            var c = tab.Comparison!;

            Assert.That(c.CanOverlay, Is.True);
            c.Mode = CompareMode.Overlay;

            var series = c.Overlay.Charts.Single().Series;
            Assert.That(series.Count(s => s.Name == Text.Get("Circle_IdealCircle")), Is.EqualTo(1), "理想円は 1 つだけ（受け入れ条件 5）");
            Assert.That(series.Count(s => s.Style == SeriesStyle.DashedLine), Is.EqualTo(2), "破線の円は 1 組だけ");
            var data = series.Where(s => s.Name.EndsWith(Text.Get("Circle_Data"), System.StringComparison.Ordinal)).ToList();
            Assert.That(data, Has.Count.EqualTo(2));
            Assert.That(data[0].ColorIndex, Is.Not.EqualTo(data[1].ColorIndex), "ずれはデータごとに見分けられる");
            Assert.That(series.Count(s => s.Style == SeriesStyle.OpenCircle), Is.EqualTo(2), "スタート点はデータごと");
            Assert.That(series.Count(s => s.Name.EndsWith(Text.Get("Circle_Start30"), System.StringComparison.Ordinal)), Is.EqualTo(2), "開始 30° の範囲はデータごと");
        }

        [Test]
        public async Task Circularity_DifferentRadius_CannotOverlay()
        {
            var (tab, _, _) = await Circles(40000);
            var c = tab.Comparison!;

            Assert.That(c.CanOverlay, Is.False, "半径が違えば重ねられない（受け入れ条件 6）");
            Assert.That(c.OverlayUnavailableReason, Does.Contain("50000").And.Contain("40000"), "理由と 2 つの半径を出す");

            c.Mode = CompareMode.Overlay;
            Assert.That(c.Mode, Is.EqualTo(CompareMode.SideBySide), "「重ねる」は選べない。「並べる」は選べる");
        }

        [Test]
        public async Task Circularity_RadiusChangedWhileOverlaying_SwitchesToSideBySideAndNotifies()
        {
            var (tab, _, b) = await Circles(50000);
            var c = tab.Comparison!;
            c.Mode = CompareMode.Overlay;
            Assert.That(c.Notice, Is.Empty);

            b.RadiusText = "40000";
            Assert.That(c.Mode, Is.EqualTo(CompareMode.Overlay), "入力欄を変えただけでは切り替えない（計算に使った半径で決める）");

            await b.RunAsync();

            Assert.That(c.Mode, Is.EqualTo(CompareMode.SideBySide), "「解析」で半径が違うようになったら並べるに切り替える");
            Assert.That(c.Notice, Does.Contain("40000"), "そのことを知らせる");

            c.Mode = CompareMode.SideBySide;
            Assert.That(c.Notice, Is.Not.Empty, "同じ比べ方を選び直しても知らせは消えない");
        }

        [Test]
        public async Task Overlay_BeforeBothAnalyzed_ShowsNoCharts()
        {
            var tab = await Open(CircularityModule.ModuleId, "cirsmpl1.csv", "cirsmpl2.csv");
            var c = tab.Comparison!;

            Assert.That(c.Mode, Is.EqualTo(CompareMode.Overlay), "重ねられるので重ねるで始まる（FR-032）");
            Assert.That(c.Overlay.HasApplied, Is.False, "両方で「解析」を押すまで重ねたグラフは出さない");
            Assert.That(c.Overlay.Charts, Is.Empty);
        }
    }
}
