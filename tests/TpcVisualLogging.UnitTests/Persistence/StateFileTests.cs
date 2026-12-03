using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.Localization;
using TpcVisualLogging.Persistence.StateFile;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;
using TpcVisualLogging.ViewModels.Shell;
using static TpcVisualLogging.UnitTests.Persistence.StateFileTestHelper;

namespace TpcVisualLogging.UnitTests.Persistence
{
    /// <summary>
    /// 状態のファイル（T098。contracts/state-file.md、FR-039〜FR-041、SC-004、User Story 5 の受け入れ条件 1、2、5〜7）。
    /// 比べる組は、主のタブと相手のタブ、比べ方、横軸のずらし量で持つ（ADR-018）。
    /// </summary>
    [TestFixture]
    public class StateFileTests
    {
        private string _folder = string.Empty;

        [SetUp]
        public void SetUp() => _folder = NewTempFolder();

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        private string PathOf(string name) => Path.Combine(_folder, name);

        /// <summary>
        /// 作業全体の例: 3 つのデータ。真円精度のタブ（列の役割を直し、入力欄を計算に使った設定から変え、目盛を決めた）と、
        /// 直線精度のタブ 2 つ（比べている。並べる、ずらし量、範囲の中の番号）。
        /// </summary>
        private static async Task<(MainViewModel Main, AnalysisTabViewModel Circle, AnalysisTabViewModel LineA, AnalysisTabViewModel LineB)> BuildWorkspace()
        {
            var main = CreateMain();
            var circle = await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            var c = (CircularityViewModel)circle.ViewModel;
            c.Dataset!.Columns[1].SetRole(new ColumnRole(ItemKind.MachinePosition, 0, 2), byUser: true);
            c.RadiusText = "50000";
            c.CenterXText = "750000";
            c.CenterYText = "800000";
            c.DeviationScaleText = "20";
            await c.RunAsync();
            c.RadiusText = "40000";
            c.Scale.Set(CircularityViewModel.AxisX, new AxisRange(-60000, 60000));

            var lineA = await OpenTab(main, LinearityModule.ModuleId, Sample("linsmpl1.csv"));
            var a = (LinearityViewModel)lineA.ViewModel;
            await a.RunAsync();
            a.RangeEndText = "1000";
            a.Scale.Set(LinearityViewModel.AxisL, new AxisRange(-5, 5));

            var lineB = await OpenTab(main, LinearityModule.ModuleId, Sample("linsmpl2.csv"));
            var b = (LinearityViewModel)lineB.ViewModel;
            b.Scale.Set(LinearityViewModel.AxisEx, new AxisRange(-1, 1));
            await b.RunAsync();

            lineA.SelectedPartner = lineB;
            lineA.Comparison!.Mode = CompareMode.SideBySide;
            lineA.Comparison.PrimaryOffsetText = "0";
            lineA.Comparison.SecondaryOffsetText = "-12.5";
            a.IndexAxis = IndexAxisMode.RangeIndex;
            main.Host.SelectedTab = circle;
            return (main, circle, lineA, lineB);
        }

        private static void AssertSameDataset(Dataset expected, Dataset actual)
        {
            Assert.That(actual.SourceFileName, Is.EqualTo(expected.SourceFileName));
            Assert.That(actual.DisplayName, Is.EqualTo(expected.DisplayName));
            Assert.That(actual.SourceFormat, Is.EqualTo(expected.SourceFormat));
            Assert.That(actual.HeaderLines, Is.EqualTo(expected.HeaderLines));
            Assert.That(actual.PointCount, Is.EqualTo(expected.PointCount));
            Assert.That(actual.Columns.Count, Is.EqualTo(expected.Columns.Count));
            for (int i = 0; i < expected.Columns.Count; i++)
            {
                var e = expected.Columns[i];
                var a = actual.Columns[i];
                Assert.That(a.HeaderText, Is.EqualTo(e.HeaderText), "列の説明行");
                Assert.That(a.ValueKind, Is.EqualTo(e.ValueKind));
                Assert.That(a.Role, Is.EqualTo(e.Role), "列の役割");
                Assert.That(a.RoleEditedByUser, Is.EqualTo(e.RoleEditedByUser), "直した印");
                Assert.That(a.Decimals?.Select(BitConverter.DoubleToInt64Bits), Is.EqualTo(e.Decimals?.Select(BitConverter.DoubleToInt64Bits)));
                Assert.That(a.HexValues, Is.EqualTo(e.HexValues));
                Assert.That(a.Times, Is.EqualTo(e.Times));
            }
        }

        private static void AssertSameScale(ScaleState expected, ScaleState actual)
        {
            var keys = expected.Ranges.Where(kv => kv.Value.HasValue).Select(kv => kv.Key)
                .Concat(actual.Ranges.Where(kv => kv.Value.HasValue).Select(kv => kv.Key)).Distinct();
            foreach (var k in keys)
            {
                Assert.That(actual.Get(k), Is.EqualTo(expected.Get(k)), "軸 " + k);
            }

            Assert.That(actual.DeviationScale, Is.EqualTo(expected.DeviationScale), "偏差スケール");
            Assert.That(actual.IndexAxis, Is.EqualTo(expected.IndexAxis), "横軸の選び方");
        }

        [Test]
        public async Task Workspace_SaveAndOpen_RestoresEverything()
        {
            var (main, circle, lineA, lineB) = await BuildWorkspace();
            var c = (CircularityViewModel)circle.ViewModel;
            var a = (LinearityViewModel)lineA.ViewModel;
            var b = (LinearityViewModel)lineB.ViewModel;
            string file = PathOf("work.tpcvw");

            Assert.That(await main.SaveWorkspaceAsync(file), Is.True);

            var opened = CreateMain();
            Assert.That(await opened.OpenStateFileAsync(file), Is.True);

            var tabs = opened.Host.Tabs;
            Assert.That(tabs.Select(t => t.Module.Id), Is.EqualTo(new[] { CircularityModule.ModuleId, LinearityModule.ModuleId, LinearityModule.ModuleId }));
            Assert.That(opened.Host.SelectedTab, Is.SameAs(tabs[0]), "選んでいたタブ");
            Assert.That(tabs.Select(t => t.Id), Is.EqualTo(new[] { circle.Id, lineA.Id, lineB.Id }), "解析の Id はファイルのまま");

            // 真円精度: データ、列の役割（直した印も）、入力欄と計算に使った設定、目盛
            var c2 = (CircularityViewModel)tabs[0].ViewModel;
            AssertSameDataset(c.Dataset!, c2.Dataset!);
            Assert.That(c2.Dataset!.Columns[1].RoleEditedByUser, Is.True);
            Assert.That(c2.RadiusText, Is.EqualTo("40000"), "入力欄の値");
            Assert.That(c2.CenterXText, Is.EqualTo("750000"));
            Assert.That(c2.AppliedSettings, Is.EqualTo(c.AppliedSettings), "計算に使った設定");
            Assert.That(c2.HasApplied, Is.True, "開いたら計算に使った設定で計算し直す");
            Assert.That(c2.Result, Is.Not.Null);
            Assert.That(c2.Result!.Distance, Is.EqualTo(c.Result!.Distance));
            Assert.That(c2.IsInputDifferentFromApplied, Is.True, "入力欄が違う印も同じ");
            Assert.That(c2.LastAnalyzedAt, Is.EqualTo(c.LastAnalyzedAt));
            Assert.That(c2.SelectedColumns, Is.EqualTo(c.SelectedColumns));
            Assert.That(c2.DeviationScaleText, Is.EqualTo("20"));
            AssertSameScale(c.Scale, c2.Scale);

            // 直線精度: 比べる組（主と相手、比べ方、ずらし量）。目盛は主の目盛を共有し、相手は自分の目盛を持ったまま
            var a2 = (LinearityViewModel)tabs[1].ViewModel;
            var b2 = (LinearityViewModel)tabs[2].ViewModel;
            AssertSameDataset(a.Dataset!, a2.Dataset!);
            AssertSameDataset(b.Dataset!, b2.Dataset!);
            Assert.That(a2.RangeEndText, Is.EqualTo("1000"));
            Assert.That(a2.AppliedSettings, Is.EqualTo(a.AppliedSettings));
            Assert.That(b2.AppliedSettings, Is.EqualTo(b.AppliedSettings));
            Assert.That(tabs[1].IsComparing, Is.True, "比べる組が戻る");
            Assert.That(tabs[1].Partner, Is.SameAs(tabs[2]));
            Assert.That(tabs[2].ComparedBy, Is.SameAs(tabs[1]));
            Assert.That(tabs[1].Comparison!.Mode, Is.EqualTo(CompareMode.SideBySide));
            Assert.That(tabs[1].Comparison!.PrimaryOffset, Is.EqualTo(0));
            Assert.That(tabs[1].Comparison!.SecondaryOffset, Is.EqualTo(-12.5));
            AssertSameScale(a.Scale, a2.Scale);
            Assert.That(b2.Scale, Is.SameAs(a2.Scale), "比べている間は主の目盛を使う");

            // 比べるのをやめると、相手は保存したときの自分の目盛に戻る
            tabs[1].StopComparing();
            lineA.StopComparing();
            Assert.That(b2.Scale, Is.Not.SameAs(a2.Scale));
            AssertSameScale(b.Scale, b2.Scale);
        }

        [Test]
        public async Task AnalysisFile_OfComparingTab_ContainsPartnerAndRestoresPair()
        {
            var (main, _, lineA, lineB) = await BuildWorkspace();
            string file = PathOf("line.tpcva");

            Assert.That(await main.SaveAnalysisAsync(lineA, file), Is.True);

            var opened = CreateMain();
            Assert.That(await opened.OpenStateFileAsync(file), Is.True);

            var tabs = opened.Host.Tabs;
            Assert.That(tabs.Count, Is.EqualTo(2), "主と相手の 2 つのタブ");
            Assert.That(tabs[0].IsComparing, Is.True);
            Assert.That(tabs[0].Partner, Is.SameAs(tabs[1]));
            Assert.That(tabs[0].Comparison!.SecondaryOffset, Is.EqualTo(-12.5));
            AssertSameDataset(lineA.ViewModel.Dataset!, tabs[0].ViewModel.Dataset!);
            AssertSameDataset(lineB.ViewModel.Dataset!, tabs[1].ViewModel.Dataset!);

            using var zip = ZipFile.OpenRead(file);
            Assert.That(zip.Entries.Count(e => e.FullName.StartsWith("data/", StringComparison.Ordinal)), Is.EqualTo(2), "2 つのデータ");
        }

        [Test]
        public async Task Manifest_And_Layout_FollowContract()
        {
            var (main, _, _, _) = await BuildWorkspace();
            string file = PathOf("work.tpcvw");
            await main.SaveWorkspaceAsync(file);

            using var zip = ZipFile.OpenRead(file);
            var names = zip.Entries.Select(e => e.FullName).ToList();
            Assert.That(names, Does.Contain("manifest.json").And.Contain("session.json"));
            Assert.That(names.Count(n => n.StartsWith("data/", StringComparison.Ordinal) && n.EndsWith(".csv", StringComparison.Ordinal)), Is.EqualTo(3), "データ 1 つにつき 1 つ");

            var manifest = JsonNode.Parse(ReadEntry(zip, "manifest.json"))!;
            Assert.That((int)manifest["formatVersion"]!, Is.EqualTo(1));
            Assert.That((string)manifest["kind"]!, Is.EqualTo("workspace"));
            Assert.That(manifest["files"]!.AsArray().Select(n => (string)n!), Is.EquivalentTo(names.Where(n => n != "manifest.json")), "manifest.json のほかに入っているファイル");

            var session = JsonNode.Parse(ReadEntry(zip, "session.json"))!;
            var circle = session["analyses"]![0]!;
            Assert.That((string)circle["kind"]!, Is.EqualTo("Circularity"));
            Assert.That((double)circle["primary"]!["inputSettings"]!["radius"]!, Is.EqualTo(40000));
            Assert.That((double)circle["primary"]!["appliedSettings"]!["radius"]!, Is.EqualTo(50000));
            Assert.That((double)circle["scale"]!["deviationScale"]!, Is.EqualTo(20));
            // 範囲を決めていない軸は "auto" か、書かない（ないときは自動）
            var y = circle["scale"]!["axes"]!["Y"];
            Assert.That(y == null || (string)y! == "auto", Is.True, "Y は自動");
            Assert.That((double)circle["scale"]!["axes"]!["X"]!["min"]!, Is.EqualTo(-60000));
            Assert.That(circle["primary"]!["columns"]!["X"]!.GetValue<int>(), Is.EqualTo(0));
            var lineA = session["analyses"]![1]!;
            Assert.That((string)lineA["comparison"]!["mode"]!, Is.EqualTo("SideBySide"));
            Assert.That((string)lineA["scale"]!["indexAxis"]!, Is.EqualTo("RangeIndex"));
            Assert.That(session["analyses"]![2]!["comparison"], Is.Null, "相手のタブの comparison は null");
        }

        private static string ReadEntry(ZipArchive zip, string name)
        {
            using var s = zip.GetEntry(name)!.Open();
            using var r = new StreamReader(s);
            return r.ReadToEnd();
        }

        [Test]
        public async Task DataCsvInsideZip_CanBeReadByCsvImporter()
        {
            var (main, circle, _, _) = await BuildWorkspace();
            string file = PathOf("work.tpcvw");
            await main.SaveWorkspaceAsync(file);

            string csv = PathOf("taken.csv");
            using (var zip = ZipFile.OpenRead(file))
            {
                string name = zip.Entries.Select(e => e.FullName).First(n => n.StartsWith("data/" + circle.ViewModel.Dataset!.Id.ToString(), StringComparison.Ordinal));
                zip.GetEntry(name)!.ExtractToFile(csv);
            }

            var r = await new CsvImporter(csv).LoadAsync(null, CancellationToken.None);
            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Dataset!.Columns[0].Decimals, Is.EqualTo(circle.ViewModel.Dataset!.Columns[0].Decimals));
        }

        [Test]
        public async Task NewerFormatVersion_WithUnknownItems_OpensAndTells()
        {
            var (main, _, _, _) = await BuildWorkspace();
            string file = PathOf("work.tpcvw");
            await main.SaveWorkspaceAsync(file);
            RewriteZip(file, entries =>
            {
                var m = JsonNode.Parse(Utf8(entries["manifest.json"]))!;
                m["formatVersion"] = 2;
                m["futureThing"] = new JsonObject { ["x"] = 1 };
                entries["manifest.json"] = Utf8(m.ToJsonString());
                var s = JsonNode.Parse(Utf8(entries["session.json"]))!;
                s["futureList"] = new JsonArray(1, 2, 3);
                s["analyses"]![0]!["futureSetting"] = "abc";
                s["analyses"]![0]!["primary"]!["inputSettings"]!["futureField"] = 5;
                s["datasets"]![0]!["columns"]![0]!["futureFlag"] = true;
                entries["session.json"] = Utf8(s.ToJsonString());
            });

            var messages = new RecordingMessages();
            var opened = CreateMain(messages);
            Assert.That(await opened.OpenStateFileAsync(file), Is.True);

            Assert.That(opened.Host.Tabs.Count, Is.EqualTo(3));
            Assert.That(messages.Messages.Select(m => m.Message), Has.Some.Contains(Strings.StateFile_NewerVersion));
        }

        [Test]
        public async Task OptionalItemsRemoved_OpensWithDefaults()
        {
            var (main, _, _, _) = await BuildWorkspace();
            string file = PathOf("work.tpcvw");
            await main.SaveWorkspaceAsync(file);
            RewriteZip(file, entries =>
            {
                var m = JsonNode.Parse(Utf8(entries["manifest.json"]))!.AsObject();
                m.Remove("createdBy");
                m.Remove("savedAt");
                m.Remove("uiLanguage");
                entries["manifest.json"] = Utf8(m.ToJsonString());
                var s = JsonNode.Parse(Utf8(entries["session.json"]))!.AsObject();
                s.Remove("selectedAnalysisId");
                foreach (var d in s["datasets"]!.AsArray())
                {
                    d!.AsObject().Remove("displayName");
                    d.AsObject().Remove("headerLines");
                    foreach (var col in d["columns"]!.AsArray())
                    {
                        col!.AsObject().Remove("roleEditedByUser");
                        col.AsObject().Remove("headerText");
                    }
                }

                foreach (var an in s["analyses"]!.AsArray())
                {
                    an!.AsObject().Remove("comparison");
                    an.AsObject().Remove("scale");
                    an["primary"]!.AsObject().Remove("lastAnalyzedAt");
                    an["primary"]!.AsObject().Remove("appliedSettings");
                }

                entries["session.json"] = Utf8(s.ToJsonString());
            });

            var opened = CreateMain();
            Assert.That(await opened.OpenStateFileAsync(file), Is.True);

            var tabs = opened.Host.Tabs;
            Assert.That(tabs.Count, Is.EqualTo(3));
            Assert.That(tabs.Any(t => t.IsComparing), Is.False, "比べる組み合わせは「なし」");
            Assert.That(tabs[0].ViewModel.Scale.Get(CircularityViewModel.AxisX), Is.Null, "目盛は「自動」");
            Assert.That(tabs[0].ViewModel.HasApplied, Is.False, "計算に使った設定がなければ、まだ計算していない");
            Assert.That(((CircularityViewModel)tabs[0].ViewModel).RadiusText, Is.EqualTo("40000"), "入力欄は残る");
            Assert.That(tabs[0].ViewModel.Dataset!.Columns.All(c => !c.RoleEditedByUser), Is.True);
            Assert.That(tabs[0].ViewModel.Dataset!.DisplayName, Is.EqualTo("cirsmpl2.csv"), "表示名がなければ元のファイル名");
        }

        private async Task<string> SavedWorkspace()
        {
            var main = CreateMain();
            await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            string file = PathOf("work.tpcvw");
            Assert.That(await main.SaveWorkspaceAsync(file), Is.True);
            return file;
        }

        private static async Task<(bool Ok, RecordingMessages Messages, MainViewModel Main)> TryOpen(string file)
        {
            var messages = new RecordingMessages();
            var main = CreateMain(messages);
            var existing = main.OpenAnalysis(LinearityModule.ModuleId);
            bool ok = await main.OpenStateFileAsync(file);
            Assert.That(main.Host.Tabs, Is.EqualTo(new[] { existing }), "壊れたファイルは開かず、今の作業はそのまま");
            return (ok, messages, main);
        }

        [Test]
        public async Task NotZip_IsNotOpened()
        {
            string file = PathOf("bad.tpcvw");
            File.WriteAllText(file, "this is not a zip");

            var (ok, messages, _) = await TryOpen(file);

            Assert.That(ok, Is.False);
            Assert.That(messages.Messages.Single().Message, Does.Contain(Strings.StateFile_Error_NotZip));
        }

        [Test]
        public async Task NoManifest_IsNotOpened()
        {
            string file = await SavedWorkspace();
            RewriteZip(file, e => e.Remove("manifest.json"));

            var (ok, messages, _) = await TryOpen(file);

            Assert.That(ok, Is.False);
            Assert.That(messages.Messages.Single().Message, Does.Contain(Strings.StateFile_Error_MissingManifest));
        }

        [Test]
        public async Task FileListedButMissing_IsNotOpened()
        {
            string file = await SavedWorkspace();
            RewriteZip(file, e => e.Remove(e.Keys.First(k => k.StartsWith("data/", StringComparison.Ordinal))));

            var (ok, messages, _) = await TryOpen(file);

            Assert.That(ok, Is.False);
            Assert.That(messages.Messages.Single().Message, Does.Contain(Strings.StateFile_Error_MissingFile.Split('{')[0]));
        }

        [Test]
        public async Task BrokenDataCsv_IsNotOpened()
        {
            string file = await SavedWorkspace();
            RewriteZip(file, e =>
            {
                string key = e.Keys.First(k => k.StartsWith("data/", StringComparison.Ordinal));
                var text = Utf8(e[key]).Split(new[] { "\r\n" }, StringSplitOptions.None).ToList();
                text[5] = "1 , ";
                e[key] = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Utf8(string.Join("\r\n", text))).ToArray();
            });

            var (ok, messages, _) = await TryOpen(file);

            Assert.That(ok, Is.False);
            Assert.That(messages.Messages.Single().Message, Does.Contain(Strings.StateFile_Error_InvalidData.Split('{')[0]));
        }

        [Test]
        public async Task BrokenSessionJson_IsNotOpened()
        {
            string file = await SavedWorkspace();
            RewriteZip(file, e => e["session.json"] = Utf8("{ \"datasets\": [ "));

            var (ok, messages, _) = await TryOpen(file);

            Assert.That(ok, Is.False);
            Assert.That(messages.Messages.Single().Message, Does.Contain(Strings.StateFile_Error_InvalidSession));
        }

        [Test]
        public async Task KindDiffersFromExtension_OpensByKindAndTells()
        {
            string file = await SavedWorkspace();
            string renamed = PathOf("really-a-workspace.tpcva");
            File.Move(file, renamed);

            var messages = new RecordingMessages();
            var main = CreateMain(messages, unsaved: new FakeUnsaved { Answer = UnsavedChangesChoice.Discard });
            var existing = main.OpenAnalysis(LinearityModule.ModuleId);
            Assert.That(await main.OpenStateFileAsync(renamed), Is.True);

            Assert.That(main.Host.Tabs.Contains(existing), Is.False, "kind が workspace なので、今の作業を置き換える");
            Assert.That(main.Host.Tabs.Single().Module.Id, Is.EqualTo(CircularityModule.ModuleId));
            Assert.That(messages.Messages.Select(m => m.Message), Has.Some.Contains(Strings.StateFile_KindMismatch.Split('{')[0]));
        }

        [Test]
        public void Reader_ReturnsReasonWithoutThrowing_ForEmptyFile()
        {
            string file = PathOf("empty.tpcvw");
            File.WriteAllBytes(file, Array.Empty<byte>());

            var r = StateFileReader.Read(file);

            Assert.That(r.IsSuccess, Is.False);
            Assert.That(r.Error, Is.EqualTo(StateFileErrorKind.NotZip));
        }
    }
}
