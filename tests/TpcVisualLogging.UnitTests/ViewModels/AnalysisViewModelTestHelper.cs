using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.UnitTests.Support;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>解析の ViewModel のテストの共通の部品。</summary>
    internal static class AnalysisViewModelTestHelper
    {
        public static readonly DateTime Now = new DateTime(2026, 12, 1, 9, 30, 0);

        public static Dataset LoadSample(string file)
        {
            var r = new CsvImporter(RepoPaths.Sample(file)).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(r.IsSuccess, Is.True);
            return r.Dataset!;
        }

        /// <summary>実際のアプリと同じく、ViewModels の部品からモジュールを探して ViewModel を作る。</summary>
        public static T Create<T>(string moduleId, Dataset dataset)
            where T : AnalysisViewModelBase
        {
            var registry = AnalysisModuleRegistry.Discover(typeof(MainViewModel).Assembly);
            var module = registry.Find(moduleId);
            Assert.That(module, Is.Not.Null, moduleId + " が見つからない");
            return (T)module!.CreateViewModel(new AnalysisContext(dataset, () => Now));
        }

        public static string[] Lines(string text) => text.Split('\n').Select(s => s.Trim()).ToArray();
    }
}
