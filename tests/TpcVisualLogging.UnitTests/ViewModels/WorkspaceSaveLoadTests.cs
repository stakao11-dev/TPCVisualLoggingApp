using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Persistence.StateFile;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Shell;
using static TpcVisualLogging.UnitTests.Persistence.StateFileTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 作業全体のファイルと解析ごとのファイルを開く・保存する（T099。User Story 5 の受け入れ条件 3、4、User Story 7 の受け入れ条件 4、FR-039）。
    /// </summary>
    [TestFixture]
    public class WorkspaceSaveLoadTests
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

        [Test]
        public async Task OpeningWorkspaceFile_ReplacesCurrentWork()
        {
            var source = CreateMain();
            await OpenTab(source, CircularityModule.ModuleId, Sample("cirsmpl1.csv"));
            await OpenTab(source, ServoResponseModule.ModuleId, Sample("servosmpl1.csv"));
            string file = PathOf("w.tpcvw");
            Assert.That(await source.SaveWorkspaceAsync(file), Is.True);

            var main = CreateMain(unsaved: new FakeUnsaved { Answer = UnsavedChangesChoice.Discard });
            await OpenTab(main, LinearityModule.ModuleId, Sample("linsmpl1.csv"));
            Assert.That(await main.OpenStateFileAsync(file), Is.True);

            Assert.That(main.Host.Tabs.Select(t => t.Module.Id), Is.EqualTo(new[] { CircularityModule.ModuleId, ServoResponseModule.ModuleId }));
            Assert.That(main.WorkspaceFilePath, Is.EqualTo(file));
            Assert.That(main.HasUnsavedChanges, Is.False, "開いた直後は保存していない変更がない");
        }

        [Test]
        public async Task OpeningAnalysisFile_AddsToCurrentWork_AndRenumbersCollidingIds()
        {
            var main = CreateMain();
            var tab = await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            string file = PathOf("a.tpcva");
            Assert.That(await main.SaveAnalysisAsync(tab, file), Is.True);

            // 同じファイルを今の作業に開く（Id が重なる）
            Assert.That(await main.OpenStateFileAsync(file), Is.True);

            Assert.That(main.Host.Tabs.Count, Is.EqualTo(2), "今の作業に加わる");
            var added = main.Host.Tabs[1];
            Assert.That(main.Host.Tabs[0], Is.SameAs(tab), "今のタブはそのまま");
            Assert.That(added.Id, Is.Not.EqualTo(tab.Id), "Id が重なれば振り直す");
            Assert.That(added.ViewModel.Dataset!.Id, Is.Not.EqualTo(tab.ViewModel.Dataset!.Id));
            Assert.That(added.ViewModel.Dataset!.SourceFileName, Is.EqualTo("cirsmpl2.csv"));
            Assert.That(main.Host.SelectedTab, Is.SameAs(added), "開いた解析を選ぶ");
            Assert.That(main.WorkspaceFilePath, Is.Null, "解析ごとのファイルは作業全体のファイルの名前を変えない");
            Assert.That(main.IsWorkspaceDirty, Is.True, "タブが加わったのは作業全体の変更");
        }

        [Test]
        public async Task OneAnalysisOfWorkspace_CanBeSavedAsAnalysisFile()
        {
            var main = CreateMain();
            await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            var line = await OpenTab(main, LinearityModule.ModuleId, Sample("linsmpl1.csv"));
            await line.ViewModel.RunAsync();
            string file = PathOf("line.tpcva");

            Assert.That(await main.SaveAnalysisAsync(line, file), Is.True);

            using (var zip = ZipFile.OpenRead(file))
            {
                using var s = zip.GetEntry("manifest.json")!.Open();
                Assert.That((string)JsonNode.Parse(s)!["kind"]!, Is.EqualTo("analysis"));
                Assert.That(zip.Entries.Count(e => e.FullName.StartsWith("data/", StringComparison.Ordinal)), Is.EqualTo(1), "その解析のデータだけ");
            }

            var opened = CreateMain();
            Assert.That(await opened.OpenStateFileAsync(file), Is.True);
            Assert.That(opened.Host.Tabs.Single().Module.Id, Is.EqualTo(LinearityModule.ModuleId));
            Assert.That(opened.Host.Tabs.Single().ViewModel.HasApplied, Is.True);
        }

        [Test]
        public async Task EmptyTab_IsSavedAndRestoredWithoutData()
        {
            var main = CreateMain();
            main.OpenAnalysis(ServoResponseModule.ModuleId);
            string file = PathOf("empty.tpcvw");
            Assert.That(await main.SaveWorkspaceAsync(file), Is.True);

            var opened = CreateMain();
            Assert.That(await opened.OpenStateFileAsync(file), Is.True);

            Assert.That(opened.Host.Tabs.Single().ViewModel.HasData, Is.False, "まだデータを読み込んでいないタブは primary が null");
        }

        [TestCase("en-US", "ja-JP")]
        [TestCase("ja-JP", "en-US")]
        public async Task FileSavedInOneLanguage_OpensInTheOther(string saveCulture, string openCulture)
        {
            var original = (Thread.CurrentThread.CurrentUICulture, Thread.CurrentThread.CurrentCulture);
            try
            {
                SetCulture(saveCulture);
                var main = CreateMain();
                var tab = await OpenTab(main, ServoResponseModule.ModuleId, Logging("tpc_6ch_sample.csv"));
                var vm = (ServoResponseViewModel)tab.ViewModel;
                vm.ControlCycleText = "0.5";
                await vm.RunAsync();
                string file = PathOf("lang.tpcvw");
                Assert.That(await main.SaveWorkspaceAsync(file), Is.True);

                using (var zip = ZipFile.OpenRead(file))
                using (var s = zip.GetEntry("manifest.json")!.Open())
                {
                    Assert.That((string)JsonNode.Parse(s)!["uiLanguage"]!, Is.EqualTo(saveCulture.Substring(0, 2)));
                }

                SetCulture(openCulture);
                var opened = CreateMain();
                Assert.That(await opened.OpenStateFileAsync(file), Is.True);

                var vm2 = (ServoResponseViewModel)opened.Host.Tabs.Single().ViewModel;
                Assert.That(vm2.Dataset!.Columns.Select(c => c.Role), Is.EqualTo(vm.Dataset!.Columns.Select(c => c.Role)), "列の役割は言語によらない");
                Assert.That(vm2.Dataset!.Columns.Select(c => c.HeaderText), Is.EqualTo(vm.Dataset!.Columns.Select(c => c.HeaderText)), "説明行は訳さずにそのまま");
                Assert.That(vm2.AppliedSettings, Is.EqualTo(vm.AppliedSettings));
                Assert.That(double.Parse(vm2.ControlCycleText, CultureInfo.CurrentCulture), Is.EqualTo(0.5));
            }
            finally
            {
                Thread.CurrentThread.CurrentUICulture = original.CurrentUICulture;
                Thread.CurrentThread.CurrentCulture = original.CurrentCulture;
            }
        }

        private static void SetCulture(string name)
        {
            Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(name);
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo(name);
        }

        [Test]
        public async Task SaveWorkspaceCommand_AsksForNameOnlyTheFirstTime()
        {
            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs);
            await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            string file = PathOf("first.tpcvw");
            dialogs.Picks.Enqueue(file);

            await main.SaveWorkspaceCommand.ExecuteAsync(null);
            Assert.That(File.Exists(file), Is.True);
            Assert.That(dialogs.SaveRequests.Single().Kind, Is.EqualTo(StateFileKind.Workspace));
            Assert.That(main.WorkspaceFilePath, Is.EqualTo(file));

            ((CircularityViewModel)main.Host.Tabs[0].ViewModel).RadiusText = "1";
            await main.SaveWorkspaceCommand.ExecuteAsync(null);
            Assert.That(dialogs.SaveRequests.Count, Is.EqualTo(1), "2 回目からは同じファイルに保存する");
            Assert.That(main.HasUnsavedChanges, Is.False);
        }

        [Test]
        public async Task SaveAnalysisCommand_SuggestsFileAndAnalysisName()
        {
            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs);
            await OpenTab(main, LinearityModule.ModuleId, Sample("linsmpl1.csv"));
            dialogs.Picks.Enqueue(PathOf("x.tpcva"));

            await main.SaveAnalysisCommand.ExecuteAsync(null);

            var (kind, suggested) = dialogs.SaveRequests.Single();
            Assert.That(kind, Is.EqualTo(StateFileKind.Analysis));
            Assert.That(suggested, Is.EqualTo("linsmpl1_Linearity.tpcva"));
            Assert.That(File.Exists(PathOf("x.tpcva")), Is.True);
        }

        [Test]
        public async Task OpenCommands_PickByKind()
        {
            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs);

            await main.OpenWorkspaceCommand.ExecuteAsync(null);
            await main.OpenAnalysisFileCommand.ExecuteAsync(null);

            Assert.That(dialogs.OpenRequests, Is.EqualTo(new[] { StateFileKind.Workspace, StateFileKind.Analysis }));
            Assert.That(main.Host.Tabs, Is.Empty, "取り消したら何もしない");
        }

        [Test]
        public async Task SaveFailure_IsReported_AndStaysDirty()
        {
            var messages = new RecordingMessages();
            var main = CreateMain(messages);
            await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            string bad = Path.Combine(_folder, "no-such-folder", "w.tpcvw");

            Assert.That(await main.SaveWorkspaceAsync(bad), Is.False);

            Assert.That(messages.Messages, Has.Count.EqualTo(1));
            Assert.That(main.HasUnsavedChanges, Is.True);
            Assert.That(main.WorkspaceFilePath, Is.Null);
        }
    }
}
