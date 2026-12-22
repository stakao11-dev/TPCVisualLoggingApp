using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Localization;
using TpcVisualLogging.Persistence.StateFile;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Shell;
using static TpcVisualLogging.UnitTests.Persistence.StateFileTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 保存の操作（T176。MVP の確認 #35、#36）。作業全体も解析ごとも「上書き保存」と「名前を付けて保存」に分け、
    /// 解析ごとの保存先はタブごとに覚える。窓のタイトルに作業全体のファイルの名前、保存していないタブの見出しに「*」を出す。
    /// </summary>
    [TestFixture]
    public class SaveCommandsTests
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

        private static void ChangeRadius(AnalysisTabViewModel tab, string text) =>
            ((CircularityViewModel)tab.ViewModel).RadiusText = text;

        // ---- 作業全体 ----

        [Test]
        public async Task SaveWorkspace_AsksOnlyWhenThereIsNoFile_AndCancelSavesNothing()
        {
            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs);
            await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));

            // 取り消すと保存しない
            await main.SaveWorkspaceCommand.ExecuteAsync(null);
            Assert.That(dialogs.SaveRequests, Has.Count.EqualTo(1));
            Assert.That(main.WorkspaceFilePath, Is.Null);
            Assert.That(main.IsWorkspaceDirty, Is.True);

            string file = PathOf("w.tpcvw");
            dialogs.Picks.Enqueue(file);
            await main.SaveWorkspaceCommand.ExecuteAsync(null);
            Assert.That(dialogs.SaveRequests, Has.Count.EqualTo(2));
            Assert.That(File.Exists(file), Is.True);
            Assert.That(main.WorkspaceFilePath, Is.EqualTo(file));

            // 名前があれば聞かずに上書きする
            ChangeRadius(main.Host.Tabs[0], "12345");
            File.Delete(file);
            await main.SaveWorkspaceCommand.ExecuteAsync(null);
            Assert.That(dialogs.SaveRequests, Has.Count.EqualTo(2), "上書き保存は保存先を聞かない");
            Assert.That(File.Exists(file), Is.True, "同じファイルに書く");
            Assert.That(main.HasUnsavedChanges, Is.False);
        }

        [Test]
        public async Task SaveWorkspaceAs_AlwaysAsks_AndChangesTheOverwriteTarget()
        {
            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs);
            await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            string first = PathOf("first.tpcvw");
            Assert.That(await main.SaveWorkspaceAsync(first), Is.True);

            // 取り消すと何も変わらない
            await main.SaveWorkspaceAsCommand.ExecuteAsync(null);
            Assert.That(dialogs.SaveRequests.Single().Kind, Is.EqualTo(StateFileKind.Workspace));
            Assert.That(dialogs.SaveRequests.Single().Suggested, Does.EndWith("first.tpcvw"), "今のファイルの名前を出す");
            Assert.That(main.WorkspaceFilePath, Is.EqualTo(first));

            string second = PathOf("second.tpcvw");
            dialogs.Picks.Enqueue(second);
            await main.SaveWorkspaceAsCommand.ExecuteAsync(null);
            Assert.That(File.Exists(second), Is.True);
            Assert.That(main.WorkspaceFilePath, Is.EqualTo(second));

            // 以後の上書き保存は新しいファイル
            ChangeRadius(main.Host.Tabs[0], "12345");
            File.Delete(second);
            await main.SaveWorkspaceCommand.ExecuteAsync(null);
            Assert.That(dialogs.SaveRequests, Has.Count.EqualTo(2));
            Assert.That(File.Exists(second), Is.True);
        }

        [Test]
        public async Task OpeningWorkspaceFile_MakesItTheOverwriteTarget()
        {
            var source = CreateMain();
            await OpenTab(source, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            string file = PathOf("w.tpcvw");
            Assert.That(await source.SaveWorkspaceAsync(file), Is.True);

            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs);
            Assert.That(await main.OpenStateFileAsync(file), Is.True);
            ChangeRadius(main.Host.Tabs[0], "12345");
            File.Delete(file);

            await main.SaveWorkspaceCommand.ExecuteAsync(null);

            Assert.That(dialogs.SaveRequests, Is.Empty);
            Assert.That(File.Exists(file), Is.True);
        }

        [Test]
        public async Task WindowTitle_ShowsWorkspaceFileName_AndUnsavedMark()
        {
            var main = CreateMain();
            Assert.That(main.WindowTitle, Is.EqualTo(Strings.AppTitle), "起動した直後");

            var tab = await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            Assert.That(main.WindowTitle, Does.StartWith(Strings.WindowTitle_Untitled + " *"), "名前がなく、変更がある");
            Assert.That(main.WindowTitle, Does.EndWith(Strings.AppTitle));

            Assert.That(await main.SaveWorkspaceAsync(PathOf("w.tpcvw")), Is.True);
            Assert.That(main.WindowTitle, Is.EqualTo("w.tpcvw - " + Strings.AppTitle));

            ChangeRadius(tab, "12345");
            Assert.That(main.WindowTitle, Is.EqualTo("w.tpcvw * - " + Strings.AppTitle), "解析の中の変更でも印が付く");
        }

        // ---- 解析ごと ----

        [Test]
        public async Task SaveAnalysis_RemembersFilePerTab_AndOverwritesWithoutAsking()
        {
            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs);
            var a = await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl1.csv"));
            var b = await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            Assert.That(main.Host.SelectedTab, Is.SameAs(b));
            Assert.That(a.FilePath, Is.Null, "新しいタブは保存先を持たない");

            // 引数のタブを保存する（選んでいるタブではなく）
            string fileA = PathOf("a.tpcva");
            dialogs.Picks.Enqueue(fileA);
            await main.SaveAnalysisCommand.ExecuteAsync(a);
            Assert.That(dialogs.SaveRequests.Single().Suggested, Does.EndWith("cirsmpl1_Circularity.tpcva"));
            Assert.That(a.FilePath, Is.EqualTo(fileA));
            Assert.That(b.FilePath, Is.Null);
            Assert.That(a.IsDirty, Is.False);

            ChangeRadius(a, "12345");
            Assert.That(a.IsDirty, Is.True);
            File.Delete(fileA);
            await main.SaveAnalysisCommand.ExecuteAsync(a);
            Assert.That(dialogs.SaveRequests, Has.Count.EqualTo(1), "上書き保存は保存先を聞かない");
            Assert.That(File.Exists(fileA), Is.True);
            Assert.That(a.IsDirty, Is.False);
        }

        [Test]
        public async Task SaveAnalysis_WithoutParameter_SavesSelectedTab()
        {
            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs);
            await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl1.csv"));
            var b = await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            string file = PathOf("b.tpcva");
            dialogs.Picks.Enqueue(file);

            await main.SaveAnalysisCommand.ExecuteAsync(null);

            Assert.That(b.FilePath, Is.EqualTo(file));
        }

        [Test]
        public async Task SaveAnalysisAs_AlwaysAsks_AndChangesTheTabsFile()
        {
            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs);
            var tab = await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            string first = PathOf("first.tpcva");
            Assert.That(await main.SaveAnalysisAsync(tab, first), Is.True);
            Assert.That(tab.FilePath, Is.EqualTo(first));

            // 取り消すと何も変わらない
            await main.SaveAnalysisAsCommand.ExecuteAsync(tab);
            Assert.That(dialogs.SaveRequests.Single().Kind, Is.EqualTo(StateFileKind.Analysis));
            Assert.That(dialogs.SaveRequests.Single().Suggested, Does.EndWith("first.tpcva"), "今のファイルの名前を出す");
            Assert.That(tab.FilePath, Is.EqualTo(first));

            string second = PathOf("second.tpcva");
            dialogs.Picks.Enqueue(second);
            await main.SaveAnalysisAsCommand.ExecuteAsync(tab);
            Assert.That(File.Exists(second), Is.True);
            Assert.That(tab.FilePath, Is.EqualTo(second));
        }

        [Test]
        public async Task OpenedTabs_KnowTheirFile_OnlyWhenOpenedFromAnalysisFileAsPrimary()
        {
            var source = CreateMain();
            var lineA = await OpenTab(source, LinearityModule.ModuleId, Sample("linsmpl1.csv"));
            await OpenTab(source, LinearityModule.ModuleId, Sample("linsmpl2.csv"));
            lineA.SelectedPartner = source.Host.Tabs[1];
            Assert.That(lineA.IsComparing, Is.True);
            string analysisFile = PathOf("pair.tpcva");
            Assert.That(await source.SaveAnalysisAsync(lineA, analysisFile), Is.True);
            string workspaceFile = PathOf("w.tpcvw");
            Assert.That(await source.SaveWorkspaceAsync(workspaceFile), Is.True);

            var main = CreateMain(unsaved: new FakeUnsaved { Answer = UnsavedChangesChoice.Discard });
            Assert.That(await main.OpenStateFileAsync(analysisFile), Is.True);
            Assert.That(main.Host.Tabs, Has.Count.EqualTo(2));
            Assert.That(main.Host.Tabs[0].IsComparing, Is.True);
            Assert.That(main.Host.Tabs[0].FilePath, Is.EqualTo(analysisFile), "主のタブは開いたファイルに上書き保存する");
            Assert.That(main.Host.Tabs[1].FilePath, Is.Null, "比べる相手として一緒に入っていたタブは保存先を持たない");

            Assert.That(await main.OpenStateFileAsync(workspaceFile), Is.True);
            Assert.That(main.Host.Tabs.Select(t => t.FilePath), Is.All.Null, "作業全体のファイルから開いたタブは保存先を持たない");
        }

        // ---- タブの見出しの印 ----

        [Test]
        public async Task TabDisplayHeader_EndsWithMark_OnlyWhenTheTabHasChanges()
        {
            var main = CreateMain();
            var tab = main.OpenAnalysis(CircularityModule.ModuleId);
            Assert.That(tab.DisplayHeader, Is.EqualTo(tab.Header), "新しいタブ");

            Assert.That(await main.OpenCsvAsync(Sample("cirsmpl2.csv")), Is.True);
            Assert.That(await main.SaveAnalysisAsync(tab, PathOf("a.tpcva")), Is.True);
            Assert.That(tab.DisplayHeader, Is.EqualTo(tab.Header));

            string original = ((CircularityViewModel)tab.ViewModel).RadiusText;
            string? changed = null;
            tab.PropertyChanged += (_, e) => changed = e.PropertyName == nameof(tab.DisplayHeader) ? e.PropertyName : changed;
            ChangeRadius(tab, "12345");
            Assert.That(tab.DisplayHeader, Is.EqualTo(tab.Header + " *"));
            Assert.That(changed, Is.EqualTo(nameof(tab.DisplayHeader)), "見出しが変わったことを知らせる");
            Assert.That(tab.Header, Does.Not.Contain("*"), "比べる相手の一覧や確認の画面に使う名前には印を付けない");

            // 元の値に戻すと印が消える
            ChangeRadius(tab, original);
            Assert.That(tab.DisplayHeader, Is.EqualTo(tab.Header));
        }
    }
}
