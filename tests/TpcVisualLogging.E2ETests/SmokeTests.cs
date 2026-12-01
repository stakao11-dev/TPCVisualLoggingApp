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

        [Test]
        public void Launch_ShowsMainWindowAndMockBanner()
        {
            using var session = AppSession.Launch();

            Assert.That(session.MainWindow.AutomationId, Is.EqualTo("MainWindow"));
            Assert.That(session.Find("MockOnlyBanner"), Is.Not.Null, "モックで動いていることを画面に常に出す（原則 I）");
            Assert.That(session.Find("DatasetList"), Is.Not.Null);
            Assert.That(session.Find("AnalysisTabs"), Is.Not.Null);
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
