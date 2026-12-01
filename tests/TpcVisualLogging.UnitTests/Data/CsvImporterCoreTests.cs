using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;

namespace TpcVisualLogging.UnitTests.Data
{
    /// <summary>
    /// CSV の読み込みの骨組み（T020。FR-001、FR-002、FR-008、FR-009、contracts/data-csv.md「読み込む CSV」）。
    /// </summary>
    [TestFixture]
    public class CsvImporterCoreTests
    {
        private static readonly Encoding Utf8Bom = new UTF8Encoding(true);
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        [OneTimeSetUp]
        public void RegisterEncodings() => EncodingSetup.Register();

        private static ImportResult Import(string text, Encoding encoding, string fileName = "test.csv",
            IProgress<double>? progress = null, CancellationToken ct = default)
        {
            byte[] preamble = encoding.GetPreamble();
            byte[] body = encoding.GetBytes(text);
            var bytes = preamble.Concat(body).ToArray();
            using var stream = new MemoryStream(bytes);
            return CsvImporter.Import(stream, fileName, progress, ct);
        }

        private static double[] Values(ImportResult r, int column) => r.Dataset!.Columns[column].Decimals!;

        [Test]
        public void Utf8WithBom_JapaneseHeader_IsRemovedAndKept()
        {
            var r = Import("機械位置[TASK0_AX1] , 機械位置[TASK0_AX2]\r\n1 , 2\r\n3 , 4\r\n", Utf8Bom);

            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Dataset!.HeaderLines, Is.EqualTo(new[] { "機械位置[TASK0_AX1] , 機械位置[TASK0_AX2]" }));
            Assert.That(r.Dataset.PointCount, Is.EqualTo(2));
            Assert.That(Values(r, 0), Is.EqualTo(new[] { 1.0, 3.0 }));
            Assert.That(Values(r, 1), Is.EqualTo(new[] { 2.0, 4.0 }));
            Assert.That(r.Dataset.Columns[0].HeaderText, Is.EqualTo("機械位置[TASK0_AX1]"));
        }

        [Test]
        public void ShiftJisWithoutBom_JapaneseHeader_IsDecoded()
        {
            var sjis = Encoding.GetEncoding(932);
            var r = Import("機械位置[TASK0_AX1] , 機械位置[TASK0_AX2]\r\n1 , 2\r\n", sjis);

            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Dataset!.HeaderLines[0], Is.EqualTo("機械位置[TASK0_AX1] , 機械位置[TASK0_AX2]"));
        }

        [TestCase("1,2\r\n3,4\r\n")]
        [TestCase("1,2\n3,4\n")]
        [TestCase("1,2\r\n3,4")]
        public void LineEndings_AreAccepted(string text)
        {
            var r = Import(text, Utf8NoBom);

            Assert.That(r.IsSuccess, Is.True);
            Assert.That(Values(r, 0), Is.EqualTo(new[] { 1.0, 3.0 }));
        }

        [Test]
        public void SpacesAroundValuesAndSeparators_AreAccepted()
        {
            // TPC-Excel のサンプルには `799991 , 799995` の形と `5087742,5087975` の形が混ざっている
            var r = Import("799991 , 799995\r\n 5087742,5087975 \r\n-3 ,  -4\r\n", Utf8NoBom);

            Assert.That(r.IsSuccess, Is.True);
            Assert.That(Values(r, 0), Is.EqualTo(new[] { 799991.0, 5087742.0, -3.0 }));
            Assert.That(Values(r, 1), Is.EqualTo(new[] { 799995.0, 5087975.0, -4.0 }));
        }

        [Test]
        public void UpToFiveHeaderLines_AreRemoved()
        {
            var r = Import("a,b\r\nc,d\r\ne,f\r\ng,h\r\ni,j\r\n1,2\r\n", Utf8NoBom);

            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Dataset!.HeaderLines.Count, Is.EqualTo(5));
            Assert.That(r.Dataset.PointCount, Is.EqualTo(1));
        }

        [Test]
        public void SixthHeaderLikeLine_IsDataAndRejected()
        {
            var r = Import("a,b\r\nc,d\r\ne,f\r\ng,h\r\ni,j\r\nk,l\r\n1,2\r\n", Utf8NoBom);

            Assert.That(r.IsSuccess, Is.False);
            Assert.That(r.Errors.Any(e => e.Kind == ImportErrorKind.NotNumber && e.LineNumber == 6 && e.ColumnNumber == 1), Is.True);
        }

        [Test]
        public void HeaderDetection_StopsAtFirstNonHeaderLine()
        {
            // 数値の行のあとの文字の行は説明行ではない（先頭から続く行だけ。TPC-Excel の RemoveHeaderRows と同じ）
            var r = Import("x,y\r\n1,2\r\nz,w\r\n", Utf8NoBom);

            Assert.That(r.IsSuccess, Is.False);
            Assert.That(r.Errors.Any(e => e.Kind == ImportErrorKind.NotNumber && e.LineNumber == 3), Is.True);
        }

        [Test]
        public void HeaderWithSomeNumericFields_IsStillHeader()
        {
            // 空でも数値でもない値を 1 つでも含めば説明行
            var r = Import("X,100\r\n1,2\r\n", Utf8NoBom);

            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Dataset!.HeaderLines.Count, Is.EqualTo(1));
        }

        [Test]
        public void TrailingEmptyLines_AreNotErrors()
        {
            var r = Import("1,2\r\n3,4\r\n\r\n\r\n", Utf8NoBom);

            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Dataset!.PointCount, Is.EqualTo(2));
        }

        [Test]
        public void EmptyFile_IsRejected()
        {
            Assert.That(Import(string.Empty, Utf8NoBom).Errors.Single().Kind, Is.EqualTo(ImportErrorKind.EmptyFile));
            Assert.That(Import(string.Empty, Utf8Bom).Errors.Single().Kind, Is.EqualTo(ImportErrorKind.EmptyFile));
            Assert.That(Import("\r\n\r\n", Utf8NoBom).Errors.Single().Kind, Is.EqualTo(ImportErrorKind.EmptyFile));
        }

        [Test]
        public void HeaderOnly_IsNoDataRows()
        {
            var r = Import("x,y\r\n", Utf8NoBom);

            Assert.That(r.Errors.Single().Kind, Is.EqualTo(ImportErrorKind.NoDataRows));
        }

        [Test]
        public void MissingValuesAndBadLines_AreAllReportedWithLineAndColumn()
        {
            string text =
                "x,y\r\n" +    // 1: 説明行
                "1,2\r\n" +    // 2
                "\r\n" +       // 3: 途中の空の行
                "3,\r\n" +     // 4: 空の値（2 列目）
                "4,5,6\r\n" +  // 5: 列の数が違う
                "7,abc\r\n" +  // 6: 数値でない（2 列目）
                "8,9\r\n";     // 7

            var r = Import(text, Utf8NoBom);

            Assert.That(r.IsSuccess, Is.False);
            Assert.That(r.TotalErrorCount, Is.EqualTo(4));
            Assert.That(r.Errors.Select(e => (e.Kind, e.LineNumber, e.ColumnNumber)), Is.EqualTo(new (ImportErrorKind, int, int?)[]
            {
                (ImportErrorKind.EmptyLine, 3, null),
                (ImportErrorKind.MissingValue, 4, 2),
                (ImportErrorKind.ColumnCountMismatch, 5, null),
                (ImportErrorKind.NotNumber, 6, 2),
            }));
        }

        [Test]
        public void ShortRow_IsColumnCountMismatch()
        {
            var r = Import("1,2\r\n3\r\n", Utf8NoBom);

            Assert.That(r.Errors.Single().Kind, Is.EqualTo(ImportErrorKind.ColumnCountMismatch));
            Assert.That(r.Errors.Single().LineNumber, Is.EqualTo(2));
        }

        [Test]
        public void InvalidUtf8_IsUnreadableEncoding()
        {
            var bytes = Utf8Bom.GetPreamble().Concat(new byte[] { 0x31, 0x2C, 0xFF, 0xFE, 0x0D, 0x0A }).ToArray();
            using var stream = new MemoryStream(bytes);

            var r = CsvImporter.Import(stream, "bad.csv", null, CancellationToken.None);

            Assert.That(r.Errors.Single().Kind, Is.EqualTo(ImportErrorKind.UnreadableEncoding));
        }

        [Test]
        public void ManyErrors_AreCappedButCounted()
        {
            var sb = new StringBuilder("1,2\r\n");
            for (int i = 0; i < ImportResult.MaxStoredErrors + 50; i++)
            {
                sb.Append("1,\r\n");
            }

            var r = Import(sb.ToString(), Utf8NoBom);

            Assert.That(r.Errors.Count, Is.EqualTo(ImportResult.MaxStoredErrors));
            Assert.That(r.TotalErrorCount, Is.EqualTo(ImportResult.MaxStoredErrors + 50));
        }

        [Test]
        public void ColumnsHaveUnknownRolesAndDecimalKind()
        {
            var two = Import("1,2\r\n", Utf8NoBom).Dataset!;
            var three = Import("1,2,3\r\n", Utf8NoBom).Dataset!;

            Assert.That(two.SourceFormat, Is.EqualTo(SourceFormat.TwoColumn));
            Assert.That(three.SourceFormat, Is.EqualTo(SourceFormat.NoHeaderMultiColumn));
            Assert.That(two.Columns.All(c => c.Role.Item == ItemKind.Unknown && c.ValueKind == ValueKind.Decimal && !c.RoleEditedByUser), Is.True);
            Assert.That(two.Columns[0].HeaderText, Is.Null);
        }

        [Test]
        public void Cancellation_Throws()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.Throws<OperationCanceledException>(() => Import("1,2\r\n", Utf8NoBom, ct: cts.Token));
        }

        [Test]
        public void Progress_ReachesOne()
        {
            var reported = new System.Collections.Generic.List<double>();
            var progress = new SyncProgress(reported.Add);

            Import(string.Concat(Enumerable.Repeat("1,2\r\n", 10000)), Utf8NoBom, progress: progress);

            Assert.That(reported, Is.Not.Empty);
            Assert.That(reported.Last(), Is.EqualTo(1.0));
            Assert.That(reported, Is.Ordered);
        }

        [Test]
        public void FileSource_LoadsByPath()
        {
            string dir = Support.SyntheticData.WorkDir(nameof(FileSource_LoadsByPath));
            string path = Path.Combine(dir, "two.csv");
            File.WriteAllText(path, "1,2\r\n3,4\r\n", Utf8NoBom);

            IDatasetSource source = new CsvImporter(path);
            var r = source.LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Dataset!.SourceFileName, Is.EqualTo("two.csv"));
        }

        /// <summary>Progress&lt;T&gt; は別のスレッドで呼ばれるので、テストではすぐ呼ぶものを使う。</summary>
        private sealed class SyncProgress : IProgress<double>
        {
            private readonly Action<double> _action;

            public SyncProgress(Action<double> action) => _action = action;

            public void Report(double value) => _action(value);
        }
    }
}
