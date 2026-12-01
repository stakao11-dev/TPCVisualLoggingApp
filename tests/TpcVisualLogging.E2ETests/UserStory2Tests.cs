using System;
using System.IO;
using FlaUI.Core.AutomationElements;
using NUnit.Framework;
using TpcVisualLogging.E2ETests.Support;

namespace TpcVisualLogging.E2ETests
{
    /// <summary>
    /// User Story 2 の主な流れ（T068〜T077。受け入れ条件 2、4。quickstart.md「人が画面で確かめる」の 2。MVP の確認 #11〜#14）。
    /// モック専用の exe だけを起動する（ADR-005）。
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

        private static AutomationElement Part(AutomationElement dialog, string automationId) =>
            AppSessionExtensions.WaitFor(() => dialog.FindFirstDescendant(cf => cf.ByAutomationId(automationId)))
            ?? throw new InvalidOperationException("部品がない: " + automationId);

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
            Assert.That(session.Find("Data.Columns.0.Item", 1), Is.Null, "列の役割の欄は、初めは帯に出さない（#12）");
            Assert.That(session.Find("Data.ColumnRoles.Summary")!.Name, Is.EqualTo("9 列").Or.EqualTo("9 columns"));

            session.SetText("Analysis.Settings.Radius", "50000");
            session.SetText("Analysis.Settings.CenterX", "-350000");
            session.SetText("Analysis.Settings.CenterY", "-300000");
            session.Click("Analysis.Run");
            Assert.That(session.Find("Analysis.Chart.Main"), Is.Not.Null);
        }

        [Test]
        public void ColumnRolesDialog_ShowsTableAndKeepsSelectionAfterEdit()
        {
            using var session = AppSession.Launch();

            session.Click("StartPage.Open.Circularity");
            session.OpenCsv(LoggingSample("tpc_9ch_sample(en).csv"));

            var dialog = session.OpenDialog("Data.ColumnRoles.Open", "ColumnRolesDialog");
            Assert.That(Part(dialog, "Data.Columns.8.Item"), Is.Not.Null, "9 つの列が表に出る（受け入れ条件 2、#13）");
            Assert.That(Part(dialog, "Data.Columns.8.Axis").AsTextBox().Text, Is.EqualTo(string.Empty), "時計は軸の番号なし");
            Assert.That(Part(dialog, "Data.Columns.2.UsedAs").Name, Is.Not.Empty, "解析に使っている列に印が出る（#14）");
            Assert.That(Part(dialog, "ColumnRolesDialog.Usage").Name, Is.Not.Empty, "この解析が使う項目の説明（#14）");

            // 選んでいる列（CH03、AX1）の軸を 5 に直して「OK」
            Part(dialog, "Data.Columns.2.Axis").AsTextBox().Text = "5";
            Part(dialog, "ColumnRolesDialog.OK").AsButton().Invoke();
            Assert.That(AppSessionExtensions.WaitFor(() => session.FindWindow("ColumnRolesDialog") == null ? new object() : null, 5), Is.Not.Null);

            Assert.That(session.SelectedText("Analysis.Columns.X"), Does.StartWith("CH03:Machine position(DEC) [TASK0;AX1]"),
                "役割を直しても、選んである列は外れない（#11）");
            Assert.That(session.SelectedText("Analysis.Columns.Y"), Does.StartWith("CH04:"));
            Assert.That(session.Find("Analysis.Columns.X.NeedsReview"), Is.Not.Null, "役割から選ぶ列と違うようになった枠は色で知らせる（#11）");
            Assert.That(session.Find("Analysis.Columns.NeedsSelection", 1), Is.Null);
        }

        [Test]
        public void ColumnRolesDialog_CancelChangesNothing()
        {
            using var session = AppSession.Launch();

            session.Click("StartPage.Open.Circularity");
            session.OpenCsv(LoggingSample("tpc_9ch_sample(en).csv"));

            var dialog = session.OpenDialog("Data.ColumnRoles.Open", "ColumnRolesDialog");
            Part(dialog, "Data.Columns.2.Axis").AsTextBox().Text = "5";
            Part(dialog, "ColumnRolesDialog.Cancel").AsButton().Invoke();
            Assert.That(AppSessionExtensions.WaitFor(() => session.FindWindow("ColumnRolesDialog") == null ? new object() : null, 5), Is.Not.Null);

            Assert.That(session.Find("Analysis.Columns.X.NeedsReview", 1), Is.Null);
            var again = session.OpenDialog("Data.ColumnRoles.Open", "ColumnRolesDialog");
            Assert.That(Part(again, "Data.Columns.2.Axis").AsTextBox().Text, Is.EqualTo("1"), "「キャンセル」では何も変えない");
            Part(again, "ColumnRolesDialog.Cancel").AsButton().Invoke();
            Assert.That(AppSessionExtensions.WaitFor(() => session.FindWindow("ColumnRolesDialog") == null ? new object() : null, 5), Is.Not.Null);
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
