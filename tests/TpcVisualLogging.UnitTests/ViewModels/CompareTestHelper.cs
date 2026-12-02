using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>比べるテストの共通の部品（ADR-018: 比べる相手は同じ解析のほかのタブ）。</summary>
    internal static class CompareTestHelper
    {
        public static MainViewModel CreateMain(AnalysisFirstFlowTests.FakeConfirm? confirm = null) =>
            new MainViewModel(
                AnalysisModuleRegistry.Discover(typeof(MainViewModel).Assembly),
                messages: new AnalysisFirstFlowTests.NullMessages(),
                confirm: confirm ?? new AnalysisFirstFlowTests.FakeConfirm());

        public static string Sample(string file) => Support.RepoPaths.Sample(file);

        /// <summary>解析を選んでタブを作り、CSV を読み込む。</summary>
        public static async Task<AnalysisTabViewModel> OpenTab(MainViewModel main, string moduleId, string file)
        {
            var tab = main.OpenAnalysis(moduleId);
            Assert.That(await main.OpenCsvAsync(Sample(file)), Is.True);
            return tab;
        }

        /// <summary>同じ解析のタブを 2 つ開いてそれぞれに読み込み、1 つ目のタブで 2 つ目を相手に選ぶ。</summary>
        public static async Task<(MainViewModel Main, AnalysisTabViewModel A, AnalysisTabViewModel B)> Compare(
            string moduleId, string first, string second, AnalysisFirstFlowTests.FakeConfirm? confirm = null)
        {
            var main = CreateMain(confirm);
            var a = await OpenTab(main, moduleId, first);
            var b = await OpenTab(main, moduleId, second);
            a.SelectedPartner = b;
            Assert.That(a.IsComparing, Is.True);
            return (main, a, b);
        }
    }
}
