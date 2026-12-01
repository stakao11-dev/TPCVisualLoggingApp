using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 解析のモジュールを探して登録し、タブで開く（T030。原則 III、FR-012、FR-014。ADR-016 で解析を先に選ぶ流れにした）。
    /// </summary>
    [TestFixture]
    public class AnalysisModuleDiscoveryTests
    {
        private static AnalysisModuleRegistry Registry() =>
            AnalysisModuleRegistry.Discover(typeof(FakeAnalysisModule).Assembly);

        [Test]
        public void TestOnlyModule_IsDiscoveredWithoutChangingExistingClasses()
        {
            var registry = Registry();

            Assert.That(registry.Modules.Select(m => m.Id), Does.Contain(FakeAnalysisModule.ModuleId));
            Assert.That(registry.Find(FakeAnalysisModule.ModuleId), Is.InstanceOf<FakeAnalysisModule>());
        }

        [Test]
        public void Modules_AreOrdered()
        {
            Assert.That(Registry().Modules.Select(m => m.Order), Is.Ordered);
        }

        [Test]
        public void TestOnlyModule_AppearsInMenu()
        {
            var main = new MainViewModel(Registry());

            Assert.That(main.AnalysisMenu.Select(m => m.Module.Id), Does.Contain(FakeAnalysisModule.ModuleId));
        }

        [Test]
        public void OpeningModule_AddsEmptyTabAndSelectsIt()
        {
            var main = new MainViewModel(Registry());

            var tab = main.OpenAnalysis(FakeAnalysisModule.ModuleId);

            Assert.That(main.Host.Tabs, Is.EqualTo(new[] { tab }));
            Assert.That(main.Host.SelectedTab, Is.SameAs(tab));
            Assert.That(tab.ViewModel, Is.InstanceOf<FakeAnalysisViewModel>());
            Assert.That(tab.ViewModel.HasData, Is.False);
        }

        [Test]
        public async Task SwitchingTabs_KeepsSettingsAndScale()
        {
            var main = new MainViewModel(Registry());
            var first = main.OpenAnalysis(FakeAnalysisModule.ModuleId);
            first.ViewModel.LoadDataset(FakeData.Dataset("a.csv"));
            var second = main.OpenAnalysis(FakeAnalysisModule.ModuleId);
            second.ViewModel.LoadDataset(FakeData.Dataset("b.csv"));

            var vm = (FakeAnalysisViewModel)first.ViewModel;
            vm.Factor = 3;
            await vm.RunAsync();
            vm.Factor = 4;
            vm.Scale.Set("x", new AxisRange(0, 5));

            main.Host.SelectedTab = second;
            main.Host.SelectedTab = first;

            Assert.That(first.ViewModel, Is.SameAs(vm), "タブを切り替えても ViewModel を作り直さない");
            Assert.That(vm.Factor, Is.EqualTo(4));
            Assert.That(vm.AppliedSettings!.Factor, Is.EqualTo(3));
            Assert.That(vm.Scale.Get("x"), Is.EqualTo(new AxisRange(0, 5)));
            Assert.That(vm.IsInputDifferentFromApplied, Is.True);
        }

        [Test]
        public void ClosingTab_RemovesIt()
        {
            var main = new MainViewModel(Registry());
            var tab = main.OpenAnalysis(FakeAnalysisModule.ModuleId);

            main.CloseTabCommand.Execute(tab);

            Assert.That(main.Host.Tabs, Is.Empty);
            Assert.That(main.Host.SelectedTab, Is.Null);
            Assert.That(main.HasNoTabs, Is.True);
        }
    }
}
