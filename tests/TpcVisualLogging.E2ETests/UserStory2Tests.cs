using System;
using System.IO;
using FlaUI.Core.AutomationElements;
using NUnit.Framework;
using TpcVisualLogging.E2ETests.Support;

namespace TpcVisualLogging.E2ETests
{
    /// <summary>
    /// User Story 2 の主な流れ（T068〜T077。受け入れ条件 2、4。quickstart.md「人が画面で確かめる」の 2）。モック専用の exe だけを起動する（ADR-005）。
    /// 真円精度のタブで 9ch の CSV を開く → 列の役割が説明行どおりに出て、X・Y の機械位置が選ばれている → 解析できる。
    /// </summary>
    [TestFixture]
    [Apartment(System.Threading.ApartmentState.STA)]
    public class UserStory2Tests
    {
        private static string LoggingSample(string file)
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
            {
                dir = dir.Parent;
            }

            return Path.Combine(dir!.FullName, "docs", "03_reference", "rtmc64", "source", "tpc-logging", file);
        }

        [Test]
        public void Circularity_NineChannel_SelectsMachinePositionsAndRuns()
        {
            using var session = AppSession.Launch();

            session.Click("StartPage.Open.Circularity");
            session.OpenCsv(LoggingSample("tpc_9ch_sample(en).csv"));

            Assert.That(session.Find("Analysis.DataFileName")!.Name, Is.EqualTo("tpc_9ch_sample(en).csv"));
            Assert.That(session.SelectedText("Analysis.Columns.X"), Is.EqualTo("CH03:Machine position(DEC) [TASK0;AX1]"),
                "X 軸の機械位置が自動で選ばれる（受け入れ条件 4）");
            Assert.That(session.SelectedText("Analysis.Columns.Y"), Is.EqualTo("CH04:Machine position(DEC) [TASK0;AX2]"));
            Assert.That(session.Find("Analysis.Columns.NeedsSelection", 2), Is.Null);

            // 列の役割の一覧（9 列。時計は軸の番号なし）
            Assert.That(session.Find("Data.Columns.8.Item"), Is.Not.Null, "9 つの列が一覧に出る（受け入れ条件 2）");
            Assert.That(session.GetText("Data.Columns.2.Axis"), Is.EqualTo("1"));
            Assert.That(session.GetText("Data.Columns.8.Axis"), Is.EqualTo(string.Empty));

            session.SetText("Analysis.Settings.Radius", "50000");
            session.SetText("Analysis.Settings.CenterX", "-350000");
            session.SetText("Analysis.Settings.CenterY", "-300000");
            session.Click("Analysis.Run");
            Assert.That(session.Find("Analysis.Chart.Main"), Is.Not.Null);
        }

        [Test]
        public void Circularity_TwoChannel_AsksToSelectColumns()
        {
            using var session = AppSession.Launch();

            session.Click("StartPage.Open.Circularity");
            session.OpenCsv(LoggingSample("tpc_2ch_sample(en).csv"));

            Assert.That(session.Find("Analysis.Columns.NeedsSelection"), Is.Not.Null,
                "機械位置が 2 軸そろわないので「列を選んでください」（FR-015）");
        }
    }
}
