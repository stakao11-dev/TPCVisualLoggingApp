using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using TpcVisualLogging.Persistence.UserSettings;

namespace TpcVisualLogging.UnitTests.Persistence
{
    /// <summary>
    /// 保存した目盛（T089。contracts/user-settings.md の scales.json、FR-037、research R9）。保存先のフォルダはテストで差し替える。
    /// </summary>
    [TestFixture]
    public class SavedScaleStoreTests
    {
        private string _folder = string.Empty;

        [SetUp]
        public void CreateFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "TpcVisualLoggingTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void DeleteFolder()
        {
            try
            {
                Directory.Delete(_folder, recursive: true);
            }
            catch (IOException)
            {
                // 消せなくてもテストの結果には関係しない
            }
        }

        private static ScaleDocument Circle(double half, double deviation) => new ScaleDocument(
            new Dictionary<string, AxisRangeDocument?>
            {
                ["X"] = new AxisRangeDocument(-half, half),
                ["Y"] = new AxisRangeDocument(-half, half),
            },
            deviation,
            null);

        [Test]
        public void NoFile_StartsEmpty()
        {
            var r = new SavedScaleStore(_folder).Load();

            Assert.That(r.Scales, Is.Empty);
            Assert.That(r.RecoveredFromBrokenFile, Is.False);
        }

        [Test]
        public void SaveAndLoad_RoundTrips()
        {
            var store = new SavedScaleStore(_folder);
            var servo = new ScaleDocument(
                new Dictionary<string, AxisRangeDocument?> { ["Time"] = new AxisRangeDocument(0, 1000.5), ["Speed"] = null },
                null,
                null);
            var line = new ScaleDocument(new Dictionary<string, AxisRangeDocument?> { ["Index"] = new AxisRangeDocument(1, 500) }, null, "RangeIndex");

            store.Upsert(new SavedScale("真円 ±60000、スケール 20", "Circularity", Circle(60000, 20)));
            store.Upsert(new SavedScale("最初の 1 秒", "ServoResponse", servo));
            store.Upsert(new SavedScale("前半", "Linearity", line));

            // 起動し直したつもりで、新しい部品で読む（受け入れ条件 4）
            var loaded = new SavedScaleStore(_folder).Load().Scales;

            Assert.That(loaded, Has.Count.EqualTo(3));
            var c = loaded.Single(s => s.AnalysisKind == "Circularity");
            Assert.That(c.Name, Is.EqualTo("真円 ±60000、スケール 20"));
            Assert.That(c.Scale.Axes["X"], Is.EqualTo(new AxisRangeDocument(-60000, 60000)));
            Assert.That(c.Scale.DeviationScale, Is.EqualTo(20));
            var s = loaded.Single(x => x.AnalysisKind == "ServoResponse");
            Assert.That(s.Scale.Axes["Time"], Is.EqualTo(new AxisRangeDocument(0, 1000.5)));
            Assert.That(s.Scale.Axes["Speed"], Is.Null, "自動の軸は auto として戻る");
            Assert.That(loaded.Single(x => x.AnalysisKind == "Linearity").Scale.IndexAxis, Is.EqualTo("RangeIndex"));
        }

        [Test]
        public void SameKindAndName_Overwrites_DifferentKindIsKept()
        {
            var store = new SavedScaleStore(_folder);
            store.Upsert(new SavedScale("A", "Circularity", Circle(60000, 20)));
            store.Upsert(new SavedScale("A", "Linearity", new ScaleDocument(new Dictionary<string, AxisRangeDocument?>(), null, null)));

            Assert.That(store.Exists("Circularity", "A"), Is.True);
            store.Upsert(new SavedScale("A", "Circularity", Circle(30000, 50)));

            var loaded = store.Load().Scales;
            Assert.That(loaded, Has.Count.EqualTo(2), "名前は解析の種類の中で重ならない");
            Assert.That(loaded.Single(x => x.AnalysisKind == "Circularity").Scale.DeviationScale, Is.EqualTo(50), "同じ種類・同じ名前は上書き");
        }

        [Test]
        public void FileIsUtf8WithoutBomAndHasFormatVersion()
        {
            var store = new SavedScaleStore(_folder);
            store.Upsert(new SavedScale("日本語の名前", "Circularity", Circle(1, 1)));

            var bytes = File.ReadAllBytes(store.FilePath);
            Assert.That(bytes.Take(3), Is.Not.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }), "UTF-8 の BOM なし（contracts/user-settings.md）");
            string text = Encoding.UTF8.GetString(bytes);
            Assert.That(text, Does.Contain("\"formatVersion\": 1").Or.Contain("\"formatVersion\":1"));
            Assert.That(text, Does.Contain("日本語の名前"));
            Assert.That(Path.GetFileName(store.FilePath), Is.EqualTo("scales.json"));
        }

        [Test]
        public void UnknownItems_AreSkipped_MissingItemsUseDefaults()
        {
            File.WriteAllText(Path.Combine(_folder, "scales.json"),
                "{ \"formatVersion\": 2, \"futureSetting\": true, \"scales\": [" +
                "{ \"name\": \"N\", \"analysisKind\": \"Circularity\", \"color\": \"red\"," +
                "  \"scale\": { \"axes\": { \"X\": \"auto\", \"Y\": { \"min\": -1, \"max\": 1, \"note\": 3 } }, \"zoom\": 2 } }," +
                "{ \"name\": \"no scale\", \"analysisKind\": \"Linearity\" } ] }",
                new UTF8Encoding(false));

            var r = new SavedScaleStore(_folder).Load();

            Assert.That(r.RecoveredFromBrokenFile, Is.False, "知らない項目は読み飛ばす");
            var n = r.Scales.Single(s => s.Name == "N");
            Assert.That(n.Scale.Axes["X"], Is.Null);
            Assert.That(n.Scale.Axes["Y"], Is.EqualTo(new AxisRangeDocument(-1, 1)));
            Assert.That(n.Scale.DeviationScale, Is.Null, "足りない項目は既定の値");
            Assert.That(r.Scales.Single(s => s.Name == "no scale").Scale.Axes, Is.Empty);
        }

        [Test]
        public void BrokenFile_IsRenamedToBak_AndStartsEmpty()
        {
            string path = Path.Combine(_folder, "scales.json");
            File.WriteAllText(path, "{ これは JSON ではない", new UTF8Encoding(false));

            var r = new SavedScaleStore(_folder).Load();

            Assert.That(r.Scales, Is.Empty, "既定の値（空）で始める");
            Assert.That(r.RecoveredFromBrokenFile, Is.True, "そのことを知らせる");
            Assert.That(File.Exists(path + ".bak"), Is.True, "壊れたファイルは .bak に名前を変えて残す");
            Assert.That(File.Exists(path), Is.False);
        }

        [Test]
        public void SaveCreatesFolder()
        {
            string nested = Path.Combine(_folder, "sub");
            var store = new SavedScaleStore(nested);

            store.Upsert(new SavedScale("A", "Circularity", Circle(1, 1)));

            Assert.That(File.Exists(Path.Combine(nested, "scales.json")), Is.True);
        }

        [Test]
        public void DefaultFolder_IsUnderLocalAppData()
        {
            Assert.That(SavedScaleStore.DefaultFolder, Does.StartWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));
            Assert.That(SavedScaleStore.DefaultFolder, Does.EndWith("TPCVisualLoggingApp"));
        }
    }
}
