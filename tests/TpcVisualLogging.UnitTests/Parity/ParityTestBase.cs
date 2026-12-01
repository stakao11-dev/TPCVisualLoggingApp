using System;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.UnitTests.Support;

namespace TpcVisualLogging.UnitTests.Parity
{
    /// <summary>V11 の正解値と比べるテストの共通の部品（SC-001、constitution 原則 II）。</summary>
    public abstract class ParityTestBase
    {
        protected static AnalysisInput LoadSample(string file)
        {
            var r = new CsvImporter(RepoPaths.Sample(file)).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(r.IsSuccess, Is.True, string.Join(", ", r.Errors));
            var d = r.Dataset!;
            return new AnalysisInput(d.Columns[0].Decimals!, d.Columns[1].Decimals!);
        }

        [OneTimeTearDown]
        public void ReportMaxDifferences()
        {
            // 許容する誤差を決めるために、比べた中での最大の差を出す（T066、T130）
            TestContext.Progress.WriteLine("[許容する誤差の記録] " + Environment.NewLine + Tolerance.Report());
        }
    }
}
