using System;
using System.IO;
using System.Linq;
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

        /// <summary>
        /// 保存の操作の置き場所（T177。MVP の確認 #35、#36）。「ファイル」メニューは作業全体の上書き保存と名前を付けて保存だけで、
        /// 解析ごとの保存はタブの中にある。解析の設定を変えると、タブの見出しと窓のタイトルに「*」が付く。
        /// </summary>
        [Test]
        public void SaveCommands_AreSplit_AndAnalysisSaveIsInsideTheTab()
        {
            using var session = AppSession.Launch();

            var menu = session.Find("Menu.File")!;
            menu.AsMenuItem().Expand();
            var desktop = session.MainWindow.Automation.GetDesktop();
            Assert.That(AppSessionExtensions.WaitFor(() => desktop.FindFirstDescendant(cf => cf.ByAutomationId("Menu.File.SaveWorkspace"))), Is.Not.Null);
            Assert.That(desktop.FindFirstDescendant(cf => cf.ByAutomationId("Menu.File.SaveWorkspaceAs")), Is.Not.Null);
            Assert.That(desktop.FindFirstDescendant(cf => cf.ByAutomationId("Menu.File.SaveAnalysis")), Is.Null, "解析ごとの保存は「ファイル」メニューに置かない");
            menu.AsMenuItem().Collapse();

            session.Click("StartPage.Open.Circularity");
            session.OpenCsv(Sample("cirsmpl2.csv"));
            Assert.That(session.Find("Analysis.Save"), Is.Not.Null, "タブの中の「保存」");
            Assert.That(session.Find("Analysis.SaveAs"), Is.Not.Null, "タブの中の「名前を付けて保存…」");

            session.SetText("Analysis.Settings.Radius", "50000");

            var header = AppSessionExtensions.WaitFor(() =>
            {
                string text = TabHeaderText(session);
                return text.TrimEnd().EndsWith("*", StringComparison.Ordinal) ? text : null;
            });
            Assert.That(header, Is.Not.Null, "保存していないタブの見出しは「*」で終わる: " + TabHeaderText(session));
            Assert.That(session.MainWindow.Title, Does.Contain("*"), "窓のタイトルにも保存していない印");
        }

        /// <summary>
        /// タブの見出しの文字（見出しの最初の文字の部品）。選んでいるタブの TabItem の下にはタブの中身も入るので、
        /// すべての文字をつなぐと、閉じるボタンの「✕」や中身の文字まで入ってしまう。
        /// </summary>
        private static string TabHeaderText(AppSession session)
        {
            var tabs = session.Find("AnalysisTabs") ?? throw new InvalidOperationException("タブがない");
            var item = tabs.FindFirstChild(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.TabItem));
            return item?.FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text))?.Name ?? string.Empty;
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
