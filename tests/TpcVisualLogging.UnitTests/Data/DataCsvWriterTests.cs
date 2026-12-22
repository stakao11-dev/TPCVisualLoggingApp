using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.UnitTests.Support;

namespace TpcVisualLogging.UnitTests.Data
{
    /// <summary>
    /// アプリが書くデータの CSV（T097。contracts/data-csv.md「アプリが書くデータの CSV」、FR-041）。
    /// 書いた CSV を読み込みでそのまま読めて、すべての値が同じになること。
    /// </summary>
    [TestFixture]
    public class DataCsvWriterTests
    {
        private static Dataset LoadLogging(string file)
        {
            var r = new CsvImporter(RepoPaths.LoggingSample(file)).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(r.IsSuccess, Is.True);
            return r.Dataset!;
        }

        private static Dataset LoadSample(string file)
        {
            var r = new CsvImporter(RepoPaths.Sample(file)).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(r.IsSuccess, Is.True);
            return r.Dataset!;
        }

        private static byte[] Write(Dataset d, string language)
        {
            using var ms = new MemoryStream();
            DataCsvWriter.Write(d, ms, language);
            return ms.ToArray();
        }

        private static Dataset Read(byte[] bytes, string name = "data.csv")
        {
            using var ms = new MemoryStream(bytes);
            var r = CsvImporter.Import(ms, name, null, CancellationToken.None);
            Assert.That(r.IsSuccess, Is.True, string.Join(", ", r.Errors));
            return r.Dataset!;
        }

        private static void AssertSameValues(Dataset expected, Dataset actual)
        {
            Assert.That(actual.PointCount, Is.EqualTo(expected.PointCount));
            Assert.That(actual.Columns.Count, Is.EqualTo(expected.Columns.Count));
            for (int c = 0; c < expected.Columns.Count; c++)
            {
                var e = expected.Columns[c];
                var a = actual.Columns[c];
                Assert.That(a.ValueKind, Is.EqualTo(e.ValueKind), "列 " + (c + 1) + " の型");
                switch (e.ValueKind)
                {
                    case ValueKind.Hex:
                        Assert.That(a.HexValues, Is.EqualTo(e.HexValues), "列 " + (c + 1));
                        break;
                    case ValueKind.Time:
                        Assert.That(a.Times, Is.EqualTo(e.Times), "列 " + (c + 1));
                        break;
                    default:
                        // 丸めずに書く（G17）ので、ビットまで同じ
                        Assert.That(a.Decimals!.Select(BitConverter.DoubleToInt64Bits), Is.EqualTo(e.Decimals!.Select(BitConverter.DoubleToInt64Bits)), "列 " + (c + 1));
                        break;
                }
            }
        }

        [TestCase("tpc_6ch_sample.csv")]
        [TestCase("tpc_9ch_sample.csv")]
        [TestCase("tpc_9ch_sample(en).csv")]
        [TestCase("tpc_2ch_sample(en).csv")]
        public void MultiColumnSamples_RoundTripAllValuesAndRoles(string file)
        {
            var original = LoadLogging(file);

            foreach (var language in new[] { "ja", "en" })
            {
                var back = Read(Write(original, language));
                AssertSameValues(original, back);

                // 説明行は日本語でも英語でも、列の役割が見分けられる（日本語の項目名が化けない）
                for (int c = 0; c < original.Columns.Count; c++)
                {
                    Assert.That(back.Columns[c].Role, Is.EqualTo(original.Columns[c].Role), language + " 列 " + (c + 1));
                }
            }
        }

        [Test]
        public void TwoColumnSample_WithoutRoles_RoundTrips()
        {
            var original = LoadSample("cirsmpl2.csv");
            var back = Read(Write(original, "ja"));
            AssertSameValues(original, back);
        }

        [Test]
        public void ValuesThatNeedAllDigits_AreNotRounded()
        {
            // -0.0 は入れない（.NET Framework の読み取りが "-0" を +0 にする。ロギングのデータでは 0 の符号に意味がない）
            var values = new[] { 0.1, 1.0 / 3, -123456.78901234567, 1e-300, double.Epsilon, 0.0, 9007199254740993.0, 1.7976931348623157e308 };
            var d = new Dataset(Guid.NewGuid(), "x.csv", SourceFormat.NoHeaderMultiColumn, Array.Empty<string>(), new[]
            {
                Column.FromDecimals(0, null, ColumnRole.Unknown(), values),
                Column.FromHex(1, null, new ColumnRole(ItemKind.AxisStatus, 0, 1), values.Select((_, i) => i == 0 ? 0xFFFFFFFFu : (uint)(i * 0x20D)).ToArray()),
                Column.FromTimes(2, null, new ColumnRole(ItemKind.Clock, null, null), values.Select((_, i) => new DateTime(2026, 12, 1, 23, 59, 50).AddSeconds(i)).ToArray()),
            });

            var back = Read(Write(d, "en"));

            AssertSameValues(d, back);
        }

        [Test]
        public void Format_IsUtf8WithBom_Crlf_SpacedComma_Ch64Header()
        {
            var original = LoadLogging("tpc_9ch_sample.csv");
            var bytes = Write(original, "ja");

            Assert.That(bytes.Take(3), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }), "UTF-8 の BOM 付き");
            string text = new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);
            var lines = text.Split(new[] { "\r\n" }, StringSplitOptions.None);
            Assert.That(text.Replace("\r\n", string.Empty).Contains("\n"), Is.False, "改行は CRLF");
            Assert.That(lines[0], Does.StartWith("CH01:"), "1 行目は 64ch 形式の説明行");
            Assert.That(lines[0], Does.Contain(" , "), "区切りは ` , `");
            Assert.That(lines[0], Does.Contain("(HEX)").And.Contain("(TIM)"));
            Assert.That(lines[1], Does.Contain(" , "));
            Assert.That(lines.Length - 1, Is.EqualTo(original.PointCount + 1), "説明行 1 行と点の数の行（最後は空）");
        }

        [Test]
        public void HexIsEightUpperDigits_TimeIsFixedFormat()
        {
            var d = new Dataset(Guid.NewGuid(), "x.csv", SourceFormat.Ch64, Array.Empty<string>(), new[]
            {
                Column.FromHex(0, null, new ColumnRole(ItemKind.AxisStatus, 0, 1), new[] { 0x20Du }),
                Column.FromTimes(1, null, new ColumnRole(ItemKind.Clock, null, null), new[] { new DateTime(2026, 1, 2, 3, 4, 5) }),
            });

            var bytes = Write(d, "en");
            string text = new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);
            var row = text.Split(new[] { "\r\n" }, StringSplitOptions.None)[1];

            Assert.That(row, Is.EqualTo("0000020D , 2026/01/02 03:04:05"));
        }

        [Test]
        public void UnknownAndUnnamedColumns_KeepTheirKindWhenReadBack()
        {
            // 役割の分からない列（説明行のない列、対応表にない項目名）も、型どおりに読み戻せる
            var d = new Dataset(Guid.NewGuid(), "x.csv", SourceFormat.NoHeaderMultiColumn, Array.Empty<string>(), new[]
            {
                Column.FromDecimals(0, null, ColumnRole.Unknown(), new[] { 1.5, 2.5 }),
                Column.FromHex(1, "謎の項目(HEX) [TASK0;AX3]", new ColumnRole(ItemKind.Unknown, 0, 3, "謎(の)項目[x],y"), new[] { 1u, 2u }),
                Column.FromDecimals(2, "X", ColumnRole.Unknown("X"), new[] { 3.0, 4.0 }),
            });

            var back = Read(Write(d, "ja"));

            AssertSameValues(d, back);
            Assert.That(back.Columns[1].Role.Task, Is.EqualTo(0));
            Assert.That(back.Columns[1].Role.Axis, Is.EqualTo(3));
        }

        [Test]
        public void FileTakenOutOfZip_IsReadAsUtf8()
        {
            // 状態のファイル（ZIP）から取り出したファイルを、そのまま読み込める（FR-041）
            var original = LoadLogging("tpc_6ch_sample.csv");
            using var zipBytes = new MemoryStream();
            using (var zip = new ZipArchive(zipBytes, ZipArchiveMode.Create, leaveOpen: true))
            {
                using var entry = zip.CreateEntry("data/a.csv").Open();
                DataCsvWriter.Write(original, entry, "ja");
            }

            string folder = Path.Combine(Path.GetTempPath(), "TpcVisualLoggingTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                zipBytes.Position = 0;
                using (var zip = new ZipArchive(zipBytes, ZipArchiveMode.Read))
                {
                    zip.GetEntry("data/a.csv")!.ExtractToFile(Path.Combine(folder, "a.csv"));
                }

                var r = new CsvImporter(Path.Combine(folder, "a.csv")).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();
                Assert.That(r.IsSuccess, Is.True);
                AssertSameValues(original, r.Dataset!);
                Assert.That(r.Dataset!.Columns.Select(c => c.Role), Is.EqualTo(original.Columns.Select(c => c.Role)));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
