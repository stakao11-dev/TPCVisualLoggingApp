using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Hosting;
using static TpcVisualLogging.UnitTests.ViewModels.CompareTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 1 つのグラフを広く出す（T167。FR-031a、ADR-020、User Story 4 の受け入れ条件 7）。
    /// どのグラフを大きくしているかは <see cref="ILayoutMemory.MaximizedChart"/>（グラフの名前。初めは null）で持つ。
    /// </summary>
    [TestFixture]
    public class ChartMaximizeTests
    {
        private static async Task<LinearityViewModel> RunLinearity(LinearityViewModel vm, string endX, string endY, string start)
        {
            vm.StartXText = "0";
            vm.StartYText = "0";
            vm.EndXText = endX;
            vm.EndYText = endY;
            vm.RangeStartText = start;
            await vm.RunAsync();
            Assert.That(vm.HasApplied, Is.True);
            return vm;
        }

        [Test]
        public async Task Toggle_SameNameReturnsToAll_OtherNameMovesToThatChart()
        {
            var main = CreateMain();
            var tab = await OpenTab(main, LinearityModule.ModuleId, "linsmpl1.csv");
            var vm = await RunLinearity((LinearityViewModel)tab.ViewModel, "300000", "400000", "101");

            Assert.That(vm.MaximizedChart, Is.Null, "初めはすべてのグラフを出す（FR-031）");

            vm.ToggleMaximizedChart("Ex");
            Assert.That(vm.MaximizedChart, Is.EqualTo("Ex"));

            vm.ToggleMaximizedChart("Locus");
            Assert.That(vm.MaximizedChart, Is.EqualTo("Locus"), "別のグラフで押すと、そのグラフに移る");

            vm.ToggleMaximizedChart("Locus");
            Assert.That(vm.MaximizedChart, Is.Null, "同じグラフでもう一度押すと、すべてに戻る");
        }

        [Test]
        public async Task Toggle_DoesNotChangeScaleOrResult()
        {
            var main = CreateMain();
            var tab = await OpenTab(main, LinearityModule.ModuleId, "linsmpl1.csv");
            var vm = await RunLinearity((LinearityViewModel)tab.ViewModel, "300000", "400000", "101");
            var result = vm.Result;
            var charts = vm.Charts;
            var ranges = vm.Scale.Ranges.ToList();

            vm.ToggleMaximizedChart("Ex");

            Assert.That(vm.Result, Is.SameAs(result), "計算し直さない");
            Assert.That(vm.Charts, Is.SameAs(charts), "グラフを作り直さない（L・Ex・Ey の横軸は共通のまま。FR-036）");
            Assert.That(vm.Scale.Ranges.ToList(), Is.EqualTo(ranges), "目盛は変えない");
        }

        [Test]
        public async Task SideBySide_BothSidesShareMaximizedChart_FromEitherSide()
        {
            var (_, tabA, tabB) = await Compare(LinearityModule.ModuleId, "linsmpl1.csv", "linsmpl2.csv");
            var a = await RunLinearity((LinearityViewModel)tabA.ViewModel, "300000", "400000", "101");
            var b = await RunLinearity((LinearityViewModel)tabB.ViewModel, "-400000", "-350000", "201");
            tabA.Comparison!.Mode = CompareMode.SideBySide;

            a.ToggleMaximizedChart("Locus");
            Assert.That(b.MaximizedChart, Is.EqualTo("Locus"), "左で押すと、右の同じグラフも大きくなる");

            b.ToggleMaximizedChart("Ey");
            Assert.That(a.MaximizedChart, Is.EqualTo("Ey"), "右で押しても、左右で同じグラフになる");

            a.ToggleMaximizedChart("Ey");
            Assert.That(a.MaximizedChart, Is.Null);
            Assert.That(b.MaximizedChart, Is.Null, "元に戻すのも左右一緒");
        }

        [Test]
        public async Task Overlay_KeepsItsOwnMaximizedChart()
        {
            var (_, tabA, tabB) = await Compare(LinearityModule.ModuleId, "linsmpl1.csv", "linsmpl2.csv");
            var a = await RunLinearity((LinearityViewModel)tabA.ViewModel, "300000", "400000", "101");
            await RunLinearity((LinearityViewModel)tabB.ViewModel, "-400000", "-350000", "201");
            var c = tabA.Comparison!;
            c.Mode = CompareMode.Overlay;

            Assert.That(c.Overlay, Is.InstanceOf<ILayoutMemory>());
            c.Overlay.ToggleMaximizedChart("L");

            Assert.That(c.Overlay.MaximizedChart, Is.EqualTo("L"), "重ねたグラフの側で持つ");
            Assert.That(a.MaximizedChart, Is.Null, "主の解析の並びは変えない");
        }

        [Test]
        public async Task StopComparing_RestoresPartnerTabState()
        {
            var (_, tabA, tabB) = await Compare(LinearityModule.ModuleId, "linsmpl1.csv", "linsmpl2.csv");
            tabA.StopComparing();
            var a = await RunLinearity((LinearityViewModel)tabA.ViewModel, "300000", "400000", "101");
            var b = await RunLinearity((LinearityViewModel)tabB.ViewModel, "-400000", "-350000", "201");

            b.ToggleMaximizedChart("Ex");
            tabA.SelectedPartner = tabB;
            tabA.Comparison!.Mode = CompareMode.SideBySide;
            Assert.That(b.MaximizedChart, Is.Null, "比べている間は、相手も主の並びになる");

            a.ToggleMaximizedChart("Locus");
            Assert.That(b.MaximizedChart, Is.EqualTo("Locus"));

            tabA.StopComparing();
            Assert.That(b.MaximizedChart, Is.EqualTo("Ex"), "比べるのをやめると、相手のタブは比べる前の状態に戻る");
            Assert.That(a.MaximizedChart, Is.EqualTo("Locus"), "主のタブは今の状態のまま");

            a.ToggleMaximizedChart("Locus");
            Assert.That(b.MaximizedChart, Is.EqualTo("Ex"), "やめたあとは左右で別");
        }
    }
}
