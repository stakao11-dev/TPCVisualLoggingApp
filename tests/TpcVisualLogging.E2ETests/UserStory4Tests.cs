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
