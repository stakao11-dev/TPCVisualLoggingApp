using FlaUI.Core.AutomationElements;
using NUnit.Framework;
using TpcVisualLogging.E2ETests.Support;

namespace TpcVisualLogging.E2ETests
{
    /// <summary>起動して主の窓と「モックで動いています」の表示が出ること（T039）。</summary>
    [TestFixture]
    [Apartment(System.Threading.ApartmentState.STA)]
    public class SmokeTests
    {
        [Test]
        public void Guard_AcceptsMockOnlyExe()
        {
            Assert.That(MockOnlyGuard.Check(AppSession.ExePath), Is.Empty);
        }

        /// <summary>
        /// 環境変数 TPCVL_INITIAL_DIR で、ファイルを選ぶ画面の初期フォルダを渡せる（contracts/user-settings.md。人の確認用の scripts/manual-check.ps1 が使う）。
        /// フォルダを付けずにファイル名だけを入れて開ければ、初期フォルダがそこになっている。
        /// </summary>
        [Test]
        public void FileDialog_StartsInTestInitialDirectory()
        {
            string csv = SampleFiles.Copy("cirsmpl2.csv");
            using var session = AppSession.Launch(initialFolder: System.IO.Path.GetDirectoryName(csv));

            session.Click("StartPage.Open.Circularity");
            session.OpenCsv("cirsmpl2.csv");

            var fileName = session.Find("Analysis.DataFileName");
            Assert.That(fileName, Is.Not.Null, "ファイル名だけで、初期フォルダの CSV を開ける");
            Assert.That(fileName!.Name, Is.EqualTo("cirsmpl2.csv"));
        }

        [Test]
        public void Launch_ShowsMainWindowAndMockBanner()
        {
            using var session = AppSession.Launch();

            Assert.That(session.MainWindow.AutomationId, Is.EqualTo("MainWindow"));
            Assert.That(session.Find("MockOnlyBanner"), Is.Not.Null, "モックで動いていることを画面に常に出す（原則 I）");
            Assert.That(session.Find("StartPage"), Is.Not.Null, "タブが 1 つもないときは最初の画面を出す（ADR-016）");
        }

        [Test]
        public void TitleBarAndExitMenu_AreAvailable()
        {
            using var session = AppSession.Launch();

            // 最小化・最大化・閉じるのボタン（MVP の確認 #5。WPF UI の TitleBar のボタンの AutomationId）
            Assert.That(session.Find("TitleBarMinimizeButton"), Is.Not.Null);
            Assert.That(session.Find("TitleBarCloseButton"), Is.Not.Null);
            var maximize = session.Find("TitleBarMaximizeButton");
            Assert.That(maximize, Is.Not.Null);

            maximize!.AsButton().Invoke();
            var state = AppSessionExtensions.WaitFor(() =>
                session.MainWindow.Patterns.Window.Pattern.WindowVisualState.Value == FlaUI.Core.Definitions.WindowVisualState.Maximized ? "max" : null, 5);
            Assert.That(state, Is.Not.Null, "最大化できる");

            session.ClickMenu("Menu.File", "Menu.File.Exit");

            Assert.That(session.WaitForExit(), Is.True, "メニューの「終了」でアプリが閉じる");
        }
    }
}
