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
    }
}
