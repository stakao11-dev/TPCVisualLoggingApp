using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Hosting;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// X-Y の軌跡（T136。FR-010、ADR-016）。真円精度・直線精度のタブで、読み込んでから最初に「解析」を押すまでだけ出す。
    /// サーボ応答精度では出さない。
    /// </summary>
    [TestFixture]
    public class LocusPreviewTests
    {
        private static T Empty<T>(string moduleId)
            where T : AnalysisViewModelBase
        {
            var registry = AnalysisModuleRegistry.Discover(typeof(TpcVisualLogging.ViewModels.Shell.MainViewModel).Assembly);
            return (T)registry.Find(moduleId)!.CreateViewModel(new AnalysisContext(null, () => Now));
        }

        [Test]
        public void Circularity_ShowsLocusAfterLoadUntilRun()
        {
            var vm = Empty<CircularityViewModel>(CircularityModule.ModuleId);
            Assert.That(vm.Preview, Is.Null, "データがなければ出さない");

            vm.LoadDataset(LoadSample("cirsmpl2.csv"));

            Assert.That(vm.Preview, Is.Not.Null);
            Assert.That(vm.Preview!.Series.Single().X.Length, Is.EqualTo(1415));
        }

        [Test]
        public async Task Circularity_LocusDisappearsAfterRun()
        {
            var vm = Empty<CircularityViewModel>(CircularityModule.ModuleId);
            vm.LoadDataset(LoadSample("cirsmpl2.csv"));
            vm.RadiusText = "50000";
            vm.CenterXText = "750000";
            vm.CenterYText = "800000";

            await vm.RunAsync();

            Assert.That(vm.Preview, Is.Null);
            Assert.That(vm.Charts, Is.Not.Empty);
        }

        [Test]
        public void Linearity_ShowsLocusAfterLoad()
        {
            var vm = Empty<LinearityViewModel>(LinearityModule.ModuleId);

            vm.LoadDataset(LoadSample("linsmpl1.csv"));

            Assert.That(vm.Preview, Is.Not.Null);
            Assert.That(vm.Preview!.XAxis.Label, Is.EqualTo("機械位置[TASK0_AX1]"), "軸の名前は説明行のまま");
        }

        [Test]
        public async Task ReloadingData_ShowsLocusAgain()
        {
            var vm = Empty<LinearityViewModel>(LinearityModule.ModuleId);
            vm.LoadDataset(LoadSample("linsmpl1.csv"));
            await vm.RunAsync();
            Assert.That(vm.Preview, Is.Null);

            vm.LoadDataset(LoadSample("linsmpl2.csv"));

            Assert.That(vm.Preview, Is.Not.Null, "データを読み込み直したら、また「解析」を押すまで出す");
        }

        [Test]
        public void ServoResponse_NeverShowsLocus()
        {
            var vm = Empty<ServoResponseViewModel>(ServoResponseModule.ModuleId);

            vm.LoadDataset(LoadSample("servosmpl1.csv"));

            Assert.That(vm.Preview, Is.Null, "サーボ応答精度では X-Y の軌跡は意味がない（MVP の確認 #4）");
        }
    }
}
