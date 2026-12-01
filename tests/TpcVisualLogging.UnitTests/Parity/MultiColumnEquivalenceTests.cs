using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Analysis.Circularity;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.Analysis.Linearity;
using TpcVisualLogging.Analysis.ServoResponse;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.UnitTests.Support;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Hosting;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.Parity
{
    /// <summary>
    /// 多列の CSV から自動で選んだ 2 列で解析した結果と、同じ値を 2 列の CSV（TPC-Excel の形）にして解析した結果が同じになる
    /// （T071。User Story 2 の受け入れ条件 8）。
    /// </summary>
    [TestFixture]
    public class MultiColumnEquivalenceTests
    {
        /// <summary>多列の見本を読み、解析のタブが自動で選んだ 2 列と、その 2 列だけを書いた 2 列の CSV を読んだものを返す。</summary>
        private static (AnalysisInput FromMulti, AnalysisInput FromTwo) Inputs(string moduleId, string file)
        {
            var r = new CsvImporter(RepoPaths.LoggingSample(file)).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(r.IsSuccess, Is.True);
            var multi = r.Dataset!;
            var vm = Create<AnalysisViewModelBase>(moduleId, multi);
            Assert.That(vm.NeedsColumnSelection, Is.False);
            var a = multi.Columns[vm.SelectedColumns[0]!.Value].Decimals!;
            var b = multi.Columns[vm.SelectedColumns[1]!.Value].Decimals!;

            // セッティング PC・TPC-Excel と同じ ` , ` 区切りの 2 列の CSV にして、もう一度読む
            var sb = new StringBuilder();
            for (int i = 0; i < a.Length; i++)
            {
                sb.Append(a[i].ToString("R", CultureInfo.InvariantCulture)).Append(" , ")
                  .Append(b[i].ToString("R", CultureInfo.InvariantCulture)).Append("\r\n");
            }

            EncodingSetup.Register();
            using var stream = new MemoryStream(Encoding.ASCII.GetBytes(sb.ToString()));
            var two = CsvImporter.Import(stream, "two.csv", null, CancellationToken.None).Dataset!;
            Assert.That(two.SourceFormat, Is.EqualTo(SourceFormat.TwoColumn));

            return (new AnalysisInput(new[] { a, b }), new AnalysisInput(new[] { two.Columns[0].Decimals!, two.Columns[1].Decimals! }));
        }

        [TestCase("tpc_6ch_sample.csv")]
        [TestCase("tpc_9ch_sample(en).csv")]
        public void Circularity_SameResult(string file)
        {
            var (multi, two) = Inputs(CircularityModule.ModuleId, file);
            var calc = new CircularityCalculator();
            var settings = new CircularitySettings(50000, -350000, -300000);

            var x = calc.Calculate(settings, multi, CancellationToken.None);
            var y = calc.Calculate(settings, two, CancellationToken.None);

            Assert.That(y.ShiftedX, Is.EqualTo(x.ShiftedX));
            Assert.That(y.ShiftedY, Is.EqualTo(x.ShiftedY));
            Assert.That(y.Theta, Is.EqualTo(x.Theta));
            Assert.That(y.Distance, Is.EqualTo(x.Distance));
            Assert.That(y.StartRangeCount, Is.EqualTo(x.StartRangeCount));
        }

        [TestCase("tpc_6ch_sample.csv")]
        [TestCase("tpc_9ch_sample(en).csv")]
        public void Linearity_SameResult(string file)
        {
            var (multi, two) = Inputs(LinearityModule.ModuleId, file);
            var calc = new LinearityCalculator();
            var settings = new LinearitySettings(0, 0, -400000, -350000, 1, multi.PointCount);

            var x = calc.Calculate(settings, multi, CancellationToken.None);
            var y = calc.Calculate(settings, two, CancellationToken.None);

            Assert.That(y.Ex, Is.EqualTo(x.Ex));
            Assert.That(y.Ey, Is.EqualTo(x.Ey));
            Assert.That(y.L, Is.EqualTo(x.L));
        }

        [TestCase("tpc_6ch_sample.csv")]
        [TestCase("tpc_9ch_sample(en).csv")]
        public void ServoResponse_SameResult(string file)
        {
            var (multi, two) = Inputs(ServoResponseModule.ModuleId, file);
            var calc = new ServoResponseCalculator();
            var settings = new ServoResponseSettings(1);

            var x = calc.Calculate(settings, multi, CancellationToken.None);
            var y = calc.Calculate(settings, two, CancellationToken.None);

            Assert.That(y.TimeMs, Is.EqualTo(x.TimeMs));
            Assert.That(y.Speed1, Is.EqualTo(x.Speed1));
            Assert.That(y.Speed2, Is.EqualTo(x.Speed2));
        }
    }
}
