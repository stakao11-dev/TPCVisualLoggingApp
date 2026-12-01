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
    /// 説明行の分解（T069。contracts/data-csv.md「説明行の形と、列の見分け方」、User Story 2 の受け入れ条件 6、7、FR-003〜FR-006、FR-009）。
    /// </summary>
    [TestFixture]
    public class HeaderParsingTests
    {
        [OneTimeSetUp]
        public void RegisterEncodings() => EncodingSetup.Register();

        private static ImportResult Import(string text)
        {
            var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray();
            using var stream = new MemoryStream(bytes);
            return CsvImporter.Import(stream, "test.csv", null, CancellationToken.None);
        }

        [TestCase("CH01:仮想指令位置(DEC) [TASK0;AX1]", ItemKind.VirtualCommandPosition, 0, 1, ValueKind.Decimal)]
        [TestCase("CH12:Machine position(DEC) [TASK3;AX12]", ItemKind.MachinePosition, 3, 12, ValueKind.Decimal)]
        [TestCase("CH07:Axis Status(HEX) [TASK0;AX2]", ItemKind.AxisStatus, 0, 2, ValueKind.Hex)]
        [TestCase("CH09:時計(TIM)", ItemKind.Clock, null, null, ValueKind.Time)]
        [TestCase("  CH09:Time(TIM)  ", ItemKind.Clock, null, null, ValueKind.Time)]
        public void Ch64_IsParsed(string text, ItemKind item, int? task, int? axis, ValueKind kind)
        {
            var p = HeaderParser.ParseColumn(text);

            Assert.That(p.Format, Is.EqualTo(SourceFormat.Ch64));
            Assert.That((p.Role.Item, p.Role.Task, p.Role.Axis, p.ValueKind), Is.EqualTo((item, task, axis, kind)));
            Assert.That(p.Text, Is.EqualTo(text.Trim()));
        }

        [TestCase("機械位置[TASK0_AX1]", ItemKind.MachinePosition, 0, 1)]
        [TestCase("Command position[TASK1_AX3]", ItemKind.CommandPosition, 1, 3)]
        public void Ch2_IsParsed(string text, ItemKind item, int task, int axis)
        {
            var p = HeaderParser.ParseColumn(text);

            Assert.That(p.Format, Is.EqualTo(SourceFormat.Ch2));
            Assert.That((p.Role.Item, p.Role.Task, p.Role.Axis, p.ValueKind), Is.EqualTo((item, (int?)task, (int?)axis, ValueKind.Decimal)));
        }

        [TestCase("CH05:MACHINE POSITION(dec) [task0;ax1]")]
        [TestCase("machine position[TASK0_AX1]")]
        [TestCase("CH05:  Machine Position  (DEC) [TASK0;AX1]")]
        public void ItemNames_IgnoreCaseAndSpaces(string text)
        {
            var p = HeaderParser.ParseColumn(text);

            Assert.That(p.Role.Item, Is.EqualTo(ItemKind.MachinePosition));
            Assert.That(p.Role.Axis, Is.EqualTo(1));
        }

        [Test]
        public void UnknownItemName_IsKeptWithFormatAndAxis()
        {
            var p = HeaderParser.ParseColumn("CH03:Following error(DEC) [TASK0;AX1]");

            Assert.That(p.Format, Is.EqualTo(SourceFormat.Ch64));
            Assert.That(p.Role.Item, Is.EqualTo(ItemKind.Unknown), "対応表にない項目名は「不明な項目」（受け入れ条件 6）");
            Assert.That(p.Role.UnknownItemName, Is.EqualTo("Following error"));
            Assert.That(p.Role.Axis, Is.EqualTo(1));
        }

        [TestCase("X")]
        [TestCase("機械位置 [TASK0_AX1]")]
        [TestCase("CH01:機械位置 [TASK0;AX1]")]
        [TestCase("CH01:機械位置(FLT) [TASK0;AX1]")]
        [TestCase("CHx:機械位置(DEC) [TASK0;AX1]")]
        public void NotMatchingAnyFormat_IsUnknownWithText(string text)
        {
            var p = HeaderParser.ParseColumn(text);

            Assert.That(p.Format, Is.Null);
            Assert.That(p.Role.Item, Is.EqualTo(ItemKind.Unknown));
            Assert.That(p.Role.UnknownItemName, Is.EqualTo(text));
            Assert.That(p.ValueKind, Is.EqualTo(ValueKind.Decimal));
        }

        [Test]
        public void OtherHeader_XY_IsTwoColumnWithUnknownRoles()
        {
            var r = Import("X , Y\r\n1 , 2\r\n3 , 4\r\n");

            Assert.That(r.IsSuccess, Is.True);
            var d = r.Dataset!;
            Assert.That(d.SourceFormat, Is.EqualTo(SourceFormat.TwoColumn));
            Assert.That(d.Columns.Select(c => c.Role.Item), Is.All.EqualTo(ItemKind.Unknown));
            Assert.That(d.Columns.Select(c => c.Role.UnknownItemName), Is.EqualTo(new[] { "X", "Y" }));
            Assert.That(d.Columns.Select(c => c.HeaderText), Is.EqualTo(new[] { "X", "Y" }));
        }

        [Test]
        public void NoHeaderThreeColumns_IsNoHeaderMultiColumn()
        {
            var r = Import("1 , 2 , 3\r\n4 , 5 , 6\r\n");

            var d = r.Dataset!;
            Assert.That(d.SourceFormat, Is.EqualTo(SourceFormat.NoHeaderMultiColumn));
            Assert.That(d.Columns.All(c => c.Role.Item == ItemKind.Unknown && c.Role.UnknownItemName == null && c.HeaderText == null), Is.True);
        }

        [Test]
        public void MixedKnownAndUnknownColumns_AreRead()
        {
            var r = Import("CH01:機械位置(DEC) [TASK0;AX1] , CH02:Foo(DEC) [TASK0;AX2]\r\n1 , 2\r\n");

            var d = r.Dataset!;
            Assert.That(d.SourceFormat, Is.EqualTo(SourceFormat.Ch64));
            Assert.That(d.Columns[0].Role.Item, Is.EqualTo(ItemKind.MachinePosition));
            Assert.That(d.Columns[1].Role.Item, Is.EqualTo(ItemKind.Unknown));
            Assert.That(d.Columns[1].Role.UnknownItemName, Is.EqualTo("Foo"));
        }

        [Test]
        public void HexAndTimeRows_AreNotTakenAsHeaderLines()
        {
            var r = Import("CH01:機械位置(DEC) [TASK0;AX1] , CH02:軸ステータス(HEX) [TASK0;AX1] , CH03:時計(TIM)\r\n" +
                           "1 , 0000020D , 2026/11/30 19:24:31\r\n" +
                           "2 , FFFFFFFF , 2026/11/30 19:24:32\r\n");

            var d = r.Dataset!;
            Assert.That(d.HeaderLines.Count, Is.EqualTo(1));
            Assert.That(d.PointCount, Is.EqualTo(2));
            Assert.That(d.Columns[1].HexValues, Is.EqualTo(new[] { 0x20Du, 0xFFFFFFFFu }));
        }

        [TestCase("0x20D")]
        [TestCase("12345678A")]
        [TestCase("GHIJ")]
        public void HexColumn_NonHexValue_IsRejected(string value)
        {
            var r = Import("CH01:機械位置(DEC) [TASK0;AX1] , CH02:軸ステータス(HEX) [TASK0;AX1]\r\n" +
                           "1 , 0000020D\r\n" +
                           "2 , " + value + "\r\n");

            Assert.That(r.IsSuccess, Is.False);
            Assert.That(r.Errors.Single().Kind, Is.EqualTo(ImportErrorKind.InvalidHex));
            Assert.That((r.Errors[0].LineNumber, r.Errors[0].ColumnNumber), Is.EqualTo((3, (int?)2)));
        }

        [TestCase("2026-11-30 19:24:31")]
        [TestCase("2026/13/30 19:24:31")]
        [TestCase("19:24:31")]
        public void TimeColumn_NonTimeValue_IsRejected(string value)
        {
            var r = Import("CH01:機械位置(DEC) [TASK0;AX1] , CH02:時計(TIM)\r\n" +
                           "1 , 2026/11/30 19:24:31\r\n" +
                           "2 , " + value + "\r\n");

            Assert.That(r.IsSuccess, Is.False);
            Assert.That(r.Errors.Single().Kind, Is.EqualTo(ImportErrorKind.InvalidTime));
            Assert.That((r.Errors[0].LineNumber, r.Errors[0].ColumnNumber), Is.EqualTo((3, (int?)2)));
        }

        [Test]
        public void DataRowWithFewerColumnsThanHeader_IsRejected()
        {
            var r = Import("CH01:機械位置(DEC) [TASK0;AX1] , CH02:機械位置(DEC) [TASK0;AX2] , CH03:指令位置(DEC) [TASK0;AX1]\r\n" +
                           "1 , 2\r\n");

            Assert.That(r.IsSuccess, Is.False);
            Assert.That(r.Errors.Single().Kind, Is.EqualTo(ImportErrorKind.ColumnCountMismatch), "列の数が説明行と違う行は読み込まない（FR-009）");
        }
    }
}
