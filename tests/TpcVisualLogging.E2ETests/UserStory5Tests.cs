using System;
using System.IO;
using FlaUI.Core.AutomationElements;
using NUnit.Framework;
using TpcVisualLogging.E2ETests.Support;

namespace TpcVisualLogging.E2ETests
{
    /// <summary>
    /// User Story 5 の閉じる前の確認（T101。FR-039a、受け入れ条件 8〜10）。モック専用の exe だけを起動する（ADR-005）。
    /// </summary>
    [TestFixture]
    [Apartment(System.Threading.ApartmentState.STA)]
    public class UserStory5Tests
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

        [Test]
        public void ClosingWithUnsavedChanges_AsksAndCancelKeepsWindowOpen()
        {
            using var session = AppSession.Launch();
            session.Click("StartPage.Open.Circularity");
            session.OpenCsv(Sample("cirsmpl2.csv"));
            session.SetText("Analysis.Settings.Radius", "50000");

            // 右上の × と同じく「ファイル」→「終了」で閉じる
            session.ClickMenu("Menu.File", "Menu.File.Exit");
            var dialog = AppSessionExtensions.WaitFor(() => session.FindWindow("UnsavedChangesDialog"), 10);
            Assert.That(dialog, Is.Not.Null, "保存していない変更の確認が出る");

            var items = dialog!.FindFirstDescendant(cf => cf.ByAutomationId("UnsavedChangesDialog.Items"));
            Assert.That(items, Is.Not.Null);
            Assert.That(items!.FindAllDescendants(cf => cf.ByText("cirsmpl2.csv", FlaUI.Core.Definitions.PropertyConditionFlags.MatchSubstring)).Length, Is.GreaterThan(0),
                "保存していない解析とデータのファイル名が並ぶ");

            dialog.FindFirstDescendant(cf => cf.ByAutomationId("UnsavedChangesDialog.Cancel"))!.AsButton().Invoke();

            Assert.That(AppSessionExtensions.WaitFor(() => session.FindWindow("UnsavedChangesDialog") == null ? new object() : null, 10), Is.Not.Null, "確認の画面が閉じる");
            Assert.That(session.WaitForExit(2), Is.False, "キャンセルなら閉じない");
            Assert.That(session.Find("Analysis.Settings.Radius"), Is.Not.Null, "作業はそのまま");
            Assert.That(session.GetText("Analysis.Settings.Radius"), Is.EqualTo("50000"));
        }

        [Test]
        public void ClosingWithoutChanges_ClosesWithoutAsking()
        {
            using var session = AppSession.Launch();

            session.ClickMenu("Menu.File", "Menu.File.Exit");

            Assert.That(session.WaitForExit(10), Is.True, "変更がなければ確かめずに閉じる");
        }
    }
}
