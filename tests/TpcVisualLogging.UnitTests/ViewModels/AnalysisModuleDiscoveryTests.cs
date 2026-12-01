using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 解析のモジュールを探して登録し、タブで開く（T030。原則 III、FR-012、FR-014）。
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
            var registry = AnalysisModuleRegistry.Discover(typeof(FakeAnalysisModule).Assembly);

            Assert.That(registry.Modules.Select(m => m.Order), Is.Ordered);
        }

        [Test]
        public void OpeningModule_AddsTabAndSelectsIt()
        {
            var main = new MainViewModel(Registry());
            var dataset = FakeData.Dataset();
            main.Datasets.Add(dataset);
            main.Datasets.Selected = main.Datasets.Items.Single();

            var tab = main.OpenAnalysis(FakeAnalysisModule.ModuleId)!;

            Assert.That(main.Host.Tabs, Is.EqualTo(new[] { tab }));
            Assert.That(main.Host.SelectedTab, Is.SameAs(tab));
            Assert.That(tab.ViewModel, Is.InstanceOf<FakeAnalysisViewModel>());
            Assert.That(tab.ViewModel.Dataset, Is.SameAs(dataset));
        }

        [Test]
        public async Task SwitchingTabs_KeepsSettingsAndScale()
        {
            var main = new MainViewModel(Registry());
            main.Datasets.Add(FakeData.Dataset("a.csv"));
            main.Datasets.Add(FakeData.Dataset("b.csv"));
            main.Datasets.Selected = main.Datasets.Items[0];
            var first = main.OpenAnalysis(FakeAnalysisModule.ModuleId)!;
            main.Datasets.Selected = main.Datasets.Items[1];
            var second = main.OpenAnalysis(FakeAnalysisModule.ModuleId)!;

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
            main.Datasets.Add(FakeData.Dataset());
            main.Datasets.Selected = main.Datasets.Items[0];
            var tab = main.OpenAnalysis(FakeAnalysisModule.ModuleId)!;

            main.Host.Close(tab);

            Assert.That(main.Host.Tabs, Is.Empty);
            Assert.That(main.Host.SelectedTab, Is.Null);
        }

        [Test]
        public void ClosingDataset_ClosesItsTabs()
        {
            var main = new MainViewModel(Registry());
            main.Datasets.Add(FakeData.Dataset("a.csv"));
            main.Datasets.Add(FakeData.Dataset("b.csv"));
            main.Datasets.Selected = main.Datasets.Items[0];
            main.OpenAnalysis(FakeAnalysisModule.ModuleId);
            main.Datasets.Selected = main.Datasets.Items[1];
            var keep = main.OpenAnalysis(FakeAnalysisModule.ModuleId)!;

            main.CloseDataset(main.Datasets.Items[0]);

            Assert.That(main.Datasets.Items.Select(d => d.DisplayName), Is.EqualTo(new[] { "b.csv" }));
            Assert.That(main.Host.Tabs, Is.EqualTo(new[] { keep }));
        }

        [Test]
        public void SameFileName_GetsNumberedDisplayName()
        {
            var main = new MainViewModel(Registry());

            main.Datasets.Add(FakeData.Dataset("same.csv"));
            main.Datasets.Add(FakeData.Dataset("same.csv"));
            main.Datasets.Add(FakeData.Dataset("same.csv"));

            Assert.That(main.Datasets.Items.Select(d => d.DisplayName), Is.EqualTo(new[] { "same.csv", "same.csv (2)", "same.csv (3)" }));
            Assert.That(main.Datasets.Items.Select(d => d.SourceFileName).Distinct(), Is.EqualTo(new[] { "same.csv" }), "元のファイル名は変えない");
        }

        [Test]
        public void OpeningWithoutSelectedDataset_ReturnsNull()
        {
            var main = new MainViewModel(Registry());

            Assert.That(main.OpenAnalysis(FakeAnalysisModule.ModuleId), Is.Null);
        }
    }
}
