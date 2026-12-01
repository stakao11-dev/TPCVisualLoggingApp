using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.UnitTests.Support;

namespace TpcVisualLogging.UnitTests.Data
{
    /// <summary>TPC-Excel V11 の 7 つのサンプルの読み込み（T041。User Story 1 の受け入れ条件 1、FR-001、FR-002）。</summary>
    [TestFixture]
    public class TwoColumnSampleImportTests
    {
        [TestCase("servosmpl1.csv", 1513)]
        [TestCase("servosmpl2.csv", 2549)]
        [TestCase("servosmpl3.csv", 689)]
        [TestCase("cirsmpl1.csv", 1511)]
        [TestCase("cirsmpl2.csv", 1415)]
        [TestCase("linsmpl1.csv", 1743)]
        [TestCase("linsmpl2.csv", 1722)]
        public void Sample_IsReadWithExpectedPointCount(string file, int points)
        {
            var r = new CsvImporter(RepoPaths.Sample(file)).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(r.IsSuccess, Is.True, string.Join(", ", r.Errors));
            Assert.That(r.Dataset!.PointCount, Is.EqualTo(points));
            Assert.That(r.Dataset.Columns.Count, Is.EqualTo(2));
            Assert.That(r.Dataset.SourceFormat, Is.EqualTo(SourceFormat.TwoColumn).Or.EqualTo(SourceFormat.Ch2));
        }

        [TestCase("linsmpl1.csv")]
        [TestCase("linsmpl2.csv")]
        public void LineSamples_HeaderIsRemovedAndKept(string file)
        {
            var r = new CsvImporter(RepoPaths.Sample(file)).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(r.Dataset!.HeaderLines.Count, Is.EqualTo(1));
            Assert.That(r.Dataset.HeaderLines[0], Does.Contain("機械位置[TASK0_AX1]"));
            Assert.That(r.Dataset.Columns[0].HeaderText, Is.EqualTo("機械位置[TASK0_AX1]"));
        }

        [Test]
        public void Linsmpl1_FirstAndLastPoints()
        {
            var d = new CsvImporter(RepoPaths.Sample("linsmpl1.csv")).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult().Dataset!;

            Assert.That(d.Columns[0].Decimals![0], Is.EqualTo(1));
            Assert.That(d.Columns[1].Decimals![0], Is.EqualTo(0));
            Assert.That(d.Columns[0].Decimals![1742], Is.EqualTo(300001));
            Assert.That(d.Columns[1].Decimals![1742], Is.EqualTo(400000));
        }
    }
}
