using System;
using System.Drawing;
using System.IO;
using System.Linq;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using NUnit.Framework;
using TpcVisualLogging.E2ETests.Support;

namespace TpcVisualLogging.E2ETests
{
    /// <summary>
    /// User Story 4 の主な流れ（T158。ADR-019。quickstart.md「人が画面で確かめる」の 4）。モック専用の exe だけを起動する（ADR-005）。
    /// 今の目盛（グラフの隅に出す値。FR-038）は、グラフの部品の HelpText で読む。
    /// </summary>
    [TestFixture]
    [Apartment(System.Threading.ApartmentState.STA)]
    public class UserStory4Tests
    {
        private static string Sample(string file)
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
            {
                dir = dir.Parent;
            }

            return Path.Combine(dir!.FullName, "docs", "03_reference", "tpcexcel", "source", "Tpc-Excel2024_V11", "sampl-data", file);
        }

        private static AutomationElement OpenServo(AppSession session)
        {
            session.Click("StartPage.Open.ServoResponse");
            session.OpenCsv(Sample("servosmpl1.csv"));
            session.SetText("Analysis.Settings.ControlCycleMs", "4");
            session.Click("Analysis.Run");
            var chart = session.Find("Analysis.Chart.Main") ?? throw new InvalidOperationException("グラフがない");
            Assert.That(AppSessionExtensions.WaitFor(() => ScaleText(chart).Length > 0 ? new object() : null, 10), Is.Not.Null, "今の目盛がグラフにある");
            return chart;
        }

        /// <summary>グラフの今の目盛（1 行に 1 つの軸。サーボ応答精度は 1 行目が横軸、2 行目が縦軸）。</summary>
        private static string ScaleText(AutomationElement chart) => chart.HelpText ?? string.Empty;

        private static string[] Lines(string text) => text.Replace("\r", string.Empty).Split('\n');

        /// <summary>今の目盛が <paramref name="until"/> を満たすまで待ち（5 秒まで）、最後に読んだ目盛を返す。</summary>
        private static string WaitScale(AutomationElement chart, Func<string, bool> until)
        {
            string last = ScaleText(chart);
            AppSessionExtensions.WaitFor(() => until(last = ScaleText(chart)) ? new object() : null, 5);
            return last;
        }

        private static Point Center(AutomationElement chart)
        {
            var r = chart.BoundingRectangle;
            return new Point(r.Left + (r.Width / 2), r.Top + (r.Height / 2));
        }

        [Test]
        public void MouseOnChart_ChangesScale_AndDoubleClickOrResetReturns()
        {
            using var session = AppSession.Launch();
            var chart = OpenServo(session);
            string initial = ScaleText(chart);

            // ホイール: グラフの中では縦横の両方（FR-035）
            Mouse.MoveTo(Center(chart));
            Mouse.Scroll(1);
            string zoomed = WaitScale(chart, t => t != initial);
            Assert.That(Lines(zoomed)[0], Is.Not.EqualTo(Lines(initial)[0]), "ホイールで横軸が変わる");
            Assert.That(Lines(zoomed)[1], Is.Not.EqualTo(Lines(initial)[1]), "ホイールで縦軸も変わる");

            // ダブルクリック: 初めの表示範囲に戻る
            Mouse.DoubleClick(MouseButton.Left);
            Assert.That(WaitScale(chart, t => t == initial), Is.EqualTo(initial), "ダブルクリックで初めの表示範囲に戻る");

            // 左ドラッグ: 移動する
            var from = Center(chart);
            Mouse.MoveTo(from);
            Mouse.Down(MouseButton.Left);
            Mouse.MoveTo(new Point(from.X + 80, from.Y + 40));
            Mouse.MoveTo(new Point(from.X + 120, from.Y + 60));
            Mouse.Up(MouseButton.Left);
            string panned = WaitScale(chart, t => t != initial);
            Assert.That(panned, Is.Not.EqualTo(initial), "左ドラッグで目盛が変わる");

            // 帯の「表示範囲を元に戻す」
            session.Click("Scale.Reset");
            Assert.That(WaitScale(chart, t => t == initial), Is.EqualTo(initial), "「表示範囲を元に戻す」で初めの表示範囲に戻る");
        }

        [Test]
        public void MouseWheelOnAxisLabels_ChangesOnlyThatAxis()
        {
            using var session = AppSession.Launch();
            var chart = OpenServo(session);
            string initial = ScaleText(chart);
            var r = chart.BoundingRectangle;

            // グラフの下には注記（量子化誤差など）の文が並ぶので、描く場所の下の端はその上
            int plotBottom = chart.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text))
                .Select(t => t.BoundingRectangle)
                .Where(b => b.Top > r.Top + (r.Height / 2))
                .Select(b => b.Top)
                .DefaultIfEmpty(r.Bottom)
                .Min();

            // 横軸の目盛の数字の上（描く場所の下の端の近く）
            Mouse.MoveTo(new Point(r.Left + (r.Width / 2), plotBottom - 20));
            Mouse.Scroll(1);
            string changed = WaitScale(chart, t => t != initial);

            Assert.That(Lines(changed)[0], Is.Not.EqualTo(Lines(initial)[0]), "横軸だけが変わる");
            Assert.That(Lines(changed)[1], Is.EqualTo(Lines(initial)[1]), "縦軸は変わらない");
        }

        /// <summary>
        /// 解析にない部品（真円精度の「表示」、どの解析にもない目盛の部品）の場所に、ViewModel の型の名前を出さない（MVP の確認 #30）。
        /// </summary>
        [TestCase("ServoResponse", "servosmpl1.csv")]
        [TestCase("Circularity", "cirsmpl2.csv")]
        [TestCase("Linearity", "linsmpl1.csv")]
        public void Band_ShowsNoTypeNames(string analysis, string file)
        {
            using var session = AppSession.Launch();
            session.Click("StartPage.Open." + analysis);
            session.OpenCsv(Sample(file));
            Assert.That(session.Find("Scale.Reset"), Is.Not.Null);

            var typeNames = session.MainWindow
                .FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text))
                .Select(t => t.Properties.Name.ValueOrDefault ?? string.Empty)
                .Where(n => n.Contains("TpcVisualLogging."))
                .ToList();
            Assert.That(typeNames, Is.Empty, "部品の型の名前が画面に出ていない");
        }

        /// <summary>
        /// 直線精度で、グラフの隅の「最大化」で 1 つだけを広く出し、もう一度押すと前の並びに戻る（T168。FR-031a、ADR-020、受け入れ条件 7）。
        /// </summary>
        [Test]
        public void Linearity_MaximizeOneChart_AndRestoreLayout()
        {
            using var session = AppSession.Launch();
            session.Click("StartPage.Open.Linearity");
            session.OpenCsv(Sample("linsmpl1.csv"));
            session.Click("Analysis.Run");
            string[] names = { "Locus", "L", "Ex", "Ey" };
            Assert.That(session.Find("Analysis.Chart.Ey"), Is.Not.Null);

            // 境界を動かしてから試す（元に戻したときに、動かしたあとの位置に戻ること）
            int locusWidth = session.Find("Analysis.Chart.Locus")!.BoundingRectangle.Width;
            var splitter = session.Find("Analysis.Splitter.Locus")!.BoundingRectangle;
            var grip = new Point(splitter.Left + (splitter.Width / 2), splitter.Top + (splitter.Height / 2));
            Mouse.MoveTo(grip);
            Mouse.Down(MouseButton.Left);
            Mouse.MoveTo(new Point(grip.X - 40, grip.Y));
            Mouse.MoveTo(new Point(grip.X - 80, grip.Y));
            Mouse.Up(MouseButton.Left);
            System.Threading.Thread.Sleep(300);

            Assert.That(session.Find("Analysis.Chart.Locus")!.BoundingRectangle.Width, Is.LessThan(locusWidth - 40), "境界を動かした");

            var before = names.ToDictionary(n => n, n => session.Find("Analysis.Chart." + n)!.BoundingRectangle);
            var area = Rectangle.FromLTRB(before["Locus"].Left, before["L"].Top, before["Ey"].Right, before["Ey"].Bottom);

            var button = session.Find("Analysis.Chart.Ex.Maximize")?.AsToggleButton();
            Assert.That(button, Is.Not.Null, "複数のグラフを出す解析では、グラフの隅に「最大化」がある");
            Assert.That(button!.ToggleState, Is.EqualTo(FlaUI.Core.Definitions.ToggleState.Off));
            button.Toggle();

            var ex = AppSessionExtensions.WaitFor(() =>
            {
                var r = session.Find("Analysis.Chart.Ex")!.BoundingRectangle;
                return r.Width > before["Ex"].Width + 100 ? (object)r : null;
            }, 5);
            Assert.That(ex, Is.Not.Null, "Ex が広くなる");
            var big = session.Find("Analysis.Chart.Ex")!.BoundingRectangle;
            Assert.That(big.Left, Is.EqualTo(area.Left).Within(3), "グラフの場所いっぱい（左）");
            Assert.That(big.Right, Is.EqualTo(area.Right).Within(3), "グラフの場所いっぱい（右）");
            Assert.That(big.Top, Is.EqualTo(area.Top).Within(3), "グラフの場所いっぱい（上）");
            Assert.That(big.Bottom, Is.EqualTo(area.Bottom).Within(3), "グラフの場所いっぱい（下）");
            foreach (var other in new[] { "Locus", "L", "Ey" })
            {
                Assert.That(session.WaitUntilGone("Analysis.Chart." + other, 3), Is.True, other + " は見えない");
            }

            Assert.That(session.WaitUntilGone("Analysis.Splitter.Locus", 3), Is.True, "境界も隠す");
            Assert.That(session.Find("Analysis.Chart.Ex.Maximize")!.AsToggleButton().ToggleState,
                Is.EqualTo(FlaUI.Core.Definitions.ToggleState.On), "今の状態は切り替えの状態で読める");

            session.Find("Analysis.Chart.Ex.Maximize")!.AsToggleButton().Toggle();
            Assert.That(session.Find("Analysis.Chart.Locus", 5), Is.Not.Null);
            System.Threading.Thread.Sleep(300);
            foreach (var n in names)
            {
                var r = session.Find("Analysis.Chart." + n)!.BoundingRectangle;
                Assert.That(r.Left, Is.EqualTo(before[n].Left).Within(2), n + " の位置が前と同じ");
                Assert.That(r.Top, Is.EqualTo(before[n].Top).Within(2), n + " の位置が前と同じ");
                Assert.That(r.Width, Is.EqualTo(before[n].Width).Within(2), n + " の大きさが前と同じ");
                Assert.That(r.Height, Is.EqualTo(before[n].Height).Within(2), n + " の大きさが前と同じ");
            }
        }

        /// <summary>グラフが 1 つだけの解析には「最大化」を出さない（ADR-020）。</summary>
        [TestCase("ServoResponse")]
        [TestCase("Circularity")]
        public void SingleChartAnalyses_HaveNoMaximize(string analysis)
        {
            using var session = AppSession.Launch();
            AutomationElement chart;
            if (analysis == "ServoResponse")
            {
                chart = OpenServo(session);
            }
            else
            {
                session.Click("StartPage.Open.Circularity");
                session.OpenCsv(Sample("cirsmpl2.csv"));
                session.SetText("Analysis.Settings.Radius", "50000");
                session.SetText("Analysis.Settings.CenterX", "750000");
                session.SetText("Analysis.Settings.CenterY", "800000");
                session.Click("Analysis.Run");
                chart = session.Find("Analysis.Chart.Main")!;
            }

            Assert.That(chart, Is.Not.Null);
            Assert.That(session.Find("Analysis.Chart.Main.Maximize", 2), Is.Null, "グラフが 1 つなら「最大化」はない");
        }

        [Test]
        public void Circularity_DeviationScaleFollowsRadius_AndFitsData()
        {
            using var session = AppSession.Launch();
            session.Click("StartPage.Open.Circularity");
            session.OpenCsv(Sample("cirsmpl2.csv"));

            // 偏差スケールは「解析の設定」の並び。半径を入れると半径 ÷ 1000 が入る（FR-022）
            session.SetText("Analysis.Settings.Radius", "30000");
            Assert.That(AppSessionExtensions.WaitFor(() => session.GetText("Analysis.Settings.DeviationScale") == "30" ? new object() : null, 5), Is.Not.Null,
                "半径 30000 → 偏差スケール 30");

            session.SetText("Analysis.Settings.Radius", "50000");
            session.SetText("Analysis.Settings.CenterX", "750000");
            session.SetText("Analysis.Settings.CenterY", "800000");
            session.Click("Analysis.Run");
            Assert.That(session.Find("Analysis.Chart.Main"), Is.Not.Null);

            // 大きすぎる値を入れてから「データに合わせる」で、全点が収まる最小の 1・2・5 の値になる
            session.SetText("Analysis.Settings.DeviationScale", "100000");
            session.Click("Analysis.Settings.FitDeviationScale");
            string fitted = AppSessionExtensions.WaitFor(() =>
            {
                string t = session.GetText("Analysis.Settings.DeviationScale");
                return t != "100000" && t.Length > 0 ? t : null;
            }, 5) ?? string.Empty;
            Assert.That(fitted, Is.Not.Empty, "「データに合わせる」で偏差スケールが変わる");
        }
    }
}
