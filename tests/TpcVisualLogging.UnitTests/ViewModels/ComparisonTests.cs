using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 比べる（T079。User Story 3 の受け入れ条件 1〜3、7。FR-032〜FR-034、ADR-008、ADR-016、spec の Edge Cases）。
    /// </summary>
    [TestFixture]
    public class ComparisonTests
    {
        private static MainViewModel CreateMain(AnalysisFirstFlowTests.FakeConfirm? confirm = null) =>
            new MainViewModel(
                AnalysisModuleRegistry.Discover(typeof(MainViewModel).Assembly),
                messages: new AnalysisFirstFlowTests.NullMessages(),
                confirm: confirm ?? new AnalysisFirstFlowTests.FakeConfirm());

        private static string Sample(string file) => Support.RepoPaths.Sample(file);

        /// <summary>真円精度のタブに 1 つ目、比べるデータに 2 つ目を読み込み、両方を V11 の入力値で解析する。</summary>
        private static async Task<(MainViewModel Main, AnalysisTabViewModel Tab, CircularityViewModel A, CircularityViewModel B)> TwoCircles(
            double radiusB = 50000)
        {
            var main = CreateMain();
            var tab = main.OpenAnalysis(CircularityModule.ModuleId);
            Assert.That(await main.OpenCsvAsync(Sample("cirsmpl1.csv")), Is.True);
            Assert.That(await main.OpenCompareCsvAsync(Sample("cirsmpl2.csv")), Is.True);
            var a = (CircularityViewModel)tab.ViewModel;
            var b = (CircularityViewModel)tab.Comparison!.Secondary;
            a.RadiusText = "50000";
            a.CenterXText = "-210000";
            a.CenterYText = "400000";
            b.RadiusText = radiusB.ToString(System.Globalization.CultureInfo.InvariantCulture);
            b.CenterXText = "750000";
            b.CenterYText = "800000";
            await a.RunAsync();
            await b.RunAsync();
            Assert.That(a.HasApplied && b.HasApplied, Is.True);
            return (main, tab, a, b);
        }

        [Test]
        public async Task OpenCompareCsv_StartsSideBySideWithSecondDataset()
        {
            var main = CreateMain();
            var tab = main.OpenAnalysis(CircularityModule.ModuleId);
            await main.OpenCsvAsync(Sample("cirsmpl1.csv"));

            bool ok = await main.OpenCompareCsvAsync(Sample("cirsmpl2.csv"));

            Assert.That(ok, Is.True);
            Assert.That(tab.IsComparing, Is.True);
            var c = tab.Comparison!;
            Assert.That(c.Mode, Is.EqualTo(CompareMode.SideBySide), "初めは並べる（受け入れ条件 1）");
            Assert.That(c.Primary, Is.SameAs(tab.ViewModel));
            Assert.That(c.Secondary, Is.TypeOf<CircularityViewModel>(), "同じ解析で相手を作る（ADR-008）");
            Assert.That(c.Secondary, Is.Not.SameAs(c.Primary));
            Assert.That(c.Primary.Dataset!.SourceFileName, Is.EqualTo("cirsmpl1.csv"));
            Assert.That(c.Secondary.Dataset!.SourceFileName, Is.EqualTo("cirsmpl2.csv"), "見出しにそれぞれのファイル名を出せる（FR-034）");
        }

        [Test]
        public async Task OpenCompareCsv_WithoutPrimaryData_DoesNothing()
        {
            var main = CreateMain();
            var tab = main.OpenAnalysis(CircularityModule.ModuleId);

            Assert.That(await main.OpenCompareCsvAsync(Sample("cirsmpl2.csv")), Is.False);
            Assert.That(tab.IsComparing, Is.False);
        }

        [Test]
        public async Task ScaleIsShared_AndChangingItChangesBothCharts()
        {
            var (_, _, a, b) = await TwoCircles();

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
            // 目盛をそろえない設定は置かない（FR-033）。ComparisonState にも解析にも、そのための値がない
            var names = typeof(ComparisonState).GetProperties().Select(p => p.Name)
                .Concat(typeof(AnalysisTabViewModel).GetProperties().Select(p => p.Name));
            Assert.That(names.Any(n => n.Contains("Link") || n.Contains("Sync") || n.Contains("Independent")), Is.False);
        }

        [Test]
        public async Task SettingsAreSeparateForEachSide()
        {
            var (_, _, a, b) = await TwoCircles();

            Assert.That(a.AppliedSettings!.CenterX, Is.EqualTo(-210000));
            Assert.That(b.AppliedSettings!.CenterX, Is.EqualTo(750000), "解析の設定は左右で別に持つ（FR-034）");
            Assert.That(a.Charts[0].AppliedSettingsText, Is.Not.EqualTo(b.Charts[0].AppliedSettingsText));
            Assert.That(a.Charts[0].Title, Does.Contain("cirsmpl1.csv"));
            Assert.That(b.Charts[0].Title, Does.Contain("cirsmpl2.csv"));
        }

        [Test]
        public async Task SideBySide_AutoAxesCoverBothDatasets()
        {
            // サーボ応答精度は点の数（時間の長さ）と速度の範囲が違う。自動の目盛は両方が入る範囲になる（spec の Edge Cases）
            var main = CreateMain();
            var tab = main.OpenAnalysis(ServoResponseModule.ModuleId);
            await main.OpenCsvAsync(Sample("servosmpl3.csv"));
            await main.OpenCompareCsvAsync(Sample("servosmpl2.csv"));
            var a = (ServoResponseViewModel)tab.ViewModel;
            var b = (ServoResponseViewModel)tab.Comparison!.Secondary;
            a.ControlCycleText = "4";
            b.ControlCycleText = "4";
            await a.RunAsync();
            await b.RunAsync();

            var xa = a.Charts[0].XAxis.Range!.Value;
            var xb = b.Charts[0].XAxis.Range!.Value;
            Assert.That(xa, Is.EqualTo(xb), "左右で同じ範囲");
            Assert.That(xa.Max, Is.GreaterThanOrEqualTo(b.Result!.TimeMs.Last()), "長いほうのデータが入る");
            Assert.That(xa.Max, Is.GreaterThanOrEqualTo(a.Result!.TimeMs.Last()));
            Assert.That(a.Charts[0].YAxis.Range, Is.EqualTo(b.Charts[0].YAxis.Range));
            Assert.That(a.OwnCharts[0].XAxis.Range, Is.Null, "相手とそろえる前のグラフは自動のまま");
        }

        [Test]
        public async Task SideBySide_CircleDefaultRangesAreUnited()
        {
            var (_, tab, a, b) = await TwoCircles(radiusB: 40000);

            Assert.That(tab.Comparison!.Mode, Is.EqualTo(CompareMode.SideBySide));
            var expected = new AxisRange(-(50000.0 * 7 / 6), 50000.0 * 7 / 6);
            Assert.That(a.Charts[0].XAxis.Range, Is.EqualTo(expected), "半径の大きいほうの ±7R/6 が両方に入る");
            Assert.That(b.Charts[0].XAxis.Range, Is.EqualTo(expected));
        }

        [Test]
        public async Task UserRangeIsUsedAsIs()
        {
            var (_, _, a, b) = await TwoCircles(radiusB: 40000);

            a.Scale.Set(CircularityViewModel.AxisY, new AxisRange(-1000, 1000));

            Assert.That(a.Charts[0].YAxis.Range, Is.EqualTo(new AxisRange(-1000, 1000)));
            Assert.That(b.Charts[0].YAxis.Range, Is.EqualTo(new AxisRange(-1000, 1000)));
            Assert.That(a.Charts[0].YAxis.IsAuto, Is.False);
        }

        [Test]
        public async Task StopComparing_ReturnsToPrimary()
        {
            var (_, tab, a, _) = await TwoCircles();
            var scale = a.Scale;

            tab.StopComparingCommand.Execute(null);

            Assert.That(tab.IsComparing, Is.False, "比べるのをやめると元の解析の画面に戻る（受け入れ条件 7）");
            Assert.That(tab.ViewModel, Is.SameAs(a));
            Assert.That(a.HasApplied, Is.True, "主の解析の結果は残る");
            Assert.That(a.Scale, Is.SameAs(scale));
            Assert.That(a.ComparePeer, Is.Null);
            Assert.That(a.Charts[0].XAxis.Range, Is.EqualTo(new AxisRange(-(50000.0 * 7 / 6), 50000.0 * 7 / 6)));
        }

        [Test]
        public async Task OpeningAnotherCompareCsv_AsksAndReplacesSecondary()
        {
            var confirm = new AnalysisFirstFlowTests.FakeConfirm { Answer = true };
            var main = CreateMain(confirm);
            var tab = main.OpenAnalysis(LinearityModule.ModuleId);
            await main.OpenCsvAsync(Sample("linsmpl1.csv"));
            await main.OpenCompareCsvAsync(Sample("linsmpl2.csv"));
            var secondary = tab.Comparison!.Secondary;

            bool ok = await main.OpenCompareCsvAsync(Sample("linsmpl1.csv"));

            Assert.That(ok, Is.True);
            Assert.That(confirm.Asked, Has.Count.EqualTo(1), "比べているデータを置き換える前に確かめる");
            Assert.That(tab.Comparison!.Secondary, Is.SameAs(secondary));
            Assert.That(secondary.Dataset!.SourceFileName, Is.EqualTo("linsmpl1.csv"));
        }

        [Test]
        public async Task ServoDisplayOptionsFollowPrimary()
        {
            var main = CreateMain();
            var tab = main.OpenAnalysis(ServoResponseModule.ModuleId);
            await main.OpenCsvAsync(Sample("servosmpl1.csv"));
            await main.OpenCompareCsvAsync(Sample("servosmpl2.csv"));
            var a = (ServoResponseViewModel)tab.ViewModel;
            var b = (ServoResponseViewModel)tab.Comparison!.Secondary;

            a.Series2Visible = false;

            Assert.That(b.Series2Visible, Is.False, "列の表示・非表示は帯に 1 つだけで、両方に効く");
        }
    }
}
