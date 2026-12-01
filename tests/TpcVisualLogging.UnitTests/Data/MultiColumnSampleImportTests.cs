using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.UnitTests.Support;

namespace TpcVisualLogging.UnitTests.Data
{
    /// <summary>
    /// セッティング PC の 5 つの見本の読み込み（T068。User Story 2 の受け入れ条件 1〜3、SC-002、FR-003〜FR-005、FR-007）。
    /// 列の役割は並び順ではなく説明行から見分ける。
    /// </summary>
    [TestFixture]
    public class MultiColumnSampleImportTests
    {
        private const ItemKind V = ItemKind.VirtualCommandPosition;
        private const ItemKind C = ItemKind.CommandPosition;
        private const ItemKind M = ItemKind.MachinePosition;
        private const ItemKind S = ItemKind.AxisStatus;
        private const ItemKind T = ItemKind.Clock;

        private static Dataset Load(string file)
        {
            var r = new CsvImporter(RepoPaths.LoggingSample(file)).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(r.IsSuccess, Is.True, string.Join(", ", r.Errors));
            return r.Dataset!;
        }

        private static void AssertRoles(Dataset d, params (ItemKind Item, int? Task, int? Axis, ValueKind Kind)[] expected)
        {
            Assert.That(d.Columns.Count, Is.EqualTo(expected.Length));
            for (int i = 0; i < expected.Length; i++)
            {
                var c = d.Columns[i];
                var e = expected[i];
                Assert.That((c.Role.Item, c.Role.Task, c.Role.Axis, c.ValueKind), Is.EqualTo(e), "列 " + (i + 1) + ": " + c.HeaderText);
                Assert.That(c.RoleEditedByUser, Is.False);
                Assert.That(c.Count, Is.EqualTo(d.PointCount));
            }
        }

        [TestCase("tpc_6ch_sample.csv", 1543)]
        [TestCase("tpc_6ch_sample(en).csv", 1614)]
        public void SixChannel_RolesFromHeader(string file, int points)
        {
            var d = Load(file);

            Assert.That(d.SourceFormat, Is.EqualTo(SourceFormat.Ch64));
            Assert.That(d.PointCount, Is.EqualTo(points));
            Assert.That(d.HeaderLines.Count, Is.EqualTo(1));
            AssertRoles(d,
                (V, 0, 1, ValueKind.Decimal), (V, 0, 2, ValueKind.Decimal),
                (C, 0, 1, ValueKind.Decimal), (C, 0, 2, ValueKind.Decimal),
                (M, 0, 1, ValueKind.Decimal), (M, 0, 2, ValueKind.Decimal));
        }

        [TestCase("tpc_9ch_sample.csv", 1702, "2026/11/30 19:24:31")]
        [TestCase("tpc_9ch_sample(en).csv", 1599, "2026/11/30 19:30:26")]
        public void NineChannel_DifferentOrderAndHexAndTime(string file, int points, string firstTime)
        {
            var d = Load(file);

            Assert.That(d.SourceFormat, Is.EqualTo(SourceFormat.Ch64));
            Assert.That(d.PointCount, Is.EqualTo(points), "16 進や日時の値の行を説明行と取り違えない");
            Assert.That(d.HeaderLines.Count, Is.EqualTo(1));
            AssertRoles(d,
                (C, 0, 1, ValueKind.Decimal), (C, 0, 2, ValueKind.Decimal),
                (M, 0, 1, ValueKind.Decimal), (M, 0, 2, ValueKind.Decimal),
                (V, 0, 1, ValueKind.Decimal), (V, 0, 2, ValueKind.Decimal),
                (S, 0, 1, ValueKind.Hex), (S, 0, 2, ValueKind.Hex),
                (T, null, null, ValueKind.Time));

            Assert.That(d.Columns[6].HexValues![0], Is.EqualTo(0x0000020Du), "軸ステータスは 16 進として読む（FR-005）");
            Assert.That(d.Columns[8].Times![0], Is.EqualTo(DateTime.ParseExact(firstTime, CsvImporter.TimeFormat, System.Globalization.CultureInfo.InvariantCulture)),
                "時計は日時として読む");
            Assert.That(d.Columns[8].Times!.Last(), Is.GreaterThanOrEqualTo(d.Columns[8].Times![0]));
        }

        [Test]
        public void TwoChannelEnglish_CommandAx1AndMachineAx2()
        {
            var d = Load("tpc_2ch_sample(en).csv");

            Assert.That(d.SourceFormat, Is.EqualTo(SourceFormat.Ch2));
            Assert.That(d.PointCount, Is.EqualTo(1471));
            AssertRoles(d, (C, 0, 1, ValueKind.Decimal), (M, 0, 2, ValueKind.Decimal));
            Assert.That(d.Columns[0].HeaderText, Is.EqualTo("Command position[TASK0_AX1]"), "説明行の文字はそのまま持つ（FR-046）");
        }

        [Test]
        public void JapaneseSample_KeepsHeaderTextAsIs()
        {
            var d = Load("tpc_6ch_sample.csv");

            Assert.That(d.Columns[4].HeaderText, Is.EqualTo("CH05:機械位置(DEC) [TASK0;AX1]"));
        }
    }
}
