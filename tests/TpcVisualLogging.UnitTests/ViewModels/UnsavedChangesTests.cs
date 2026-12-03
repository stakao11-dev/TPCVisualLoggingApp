using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Localization;
using TpcVisualLogging.Persistence.StateFile;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;
using TpcVisualLogging.ViewModels.Shell;
using static TpcVisualLogging.UnitTests.Persistence.StateFileTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 保存していない変更（T100。FR-039a、ADR-014、data-model §3「閉じるときの確認」、User Story 5 の受け入れ条件 8〜10）。
    /// 解析の中の変更（解析ごとの印）と、作業全体の変更（作業全体の印）を分けて数える。
    /// </summary>
    [TestFixture]
    public class UnsavedChangesTests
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

        /// <summary>真円精度のタブ 1 つ（データあり）を作業全体のファイルに保存した、変更のない状態。</summary>
        private async Task<(MainViewModel Main, AnalysisTabViewModel Tab, CircularityViewModel Vm)> SavedCircle(
            FakeUnsaved? unsaved = null, FakeFileDialogs? dialogs = null)
        {
            var main = CreateMain(dialogs: dialogs, unsaved: unsaved);
            var tab = await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            var vm = (CircularityViewModel)tab.ViewModel;
            vm.RadiusText = "50000";
            vm.CenterXText = "750000";
            vm.CenterYText = "800000";
            await vm.RunAsync();
            Assert.That(await main.SaveWorkspaceAsync(PathOf("w.tpcvw")), Is.True);
            Assert.That(main.HasUnsavedChanges, Is.False);
            return (main, tab, vm);
        }

        [Test]
        public async Task InputChange_MakesAnalysisDirty_AndUndoMakesItClean()
        {
            var (main, tab, vm) = await SavedCircle();

            vm.CenterXText = "1";
            Assert.That(tab.IsDirty, Is.True, "入力欄の変更");
            Assert.That(main.IsWorkspaceDirty, Is.False, "解析の中の変更は作業全体の印にしない");
            Assert.That(main.HasUnsavedChanges, Is.True);

            vm.CenterXText = "750000";
            Assert.That(tab.IsDirty, Is.False, "元の値に戻すと変更なし");
            Assert.That(main.HasUnsavedChanges, Is.False);
        }

        [Test]
        public async Task AppliedSettings_Scale_Columns_AreAnalysisChanges()
        {
            var (_, tab, vm) = await SavedCircle();

            vm.RadiusText = "40000";
            await vm.RunAsync();
            vm.RadiusText = "50000";
            Assert.That(tab.IsDirty, Is.True, "計算に使った設定が変わった");
            await vm.RunAsync();
            Assert.That(tab.IsDirty, Is.False, "同じ設定でもう一度計算しただけなら変更なし");

            vm.Scale.Set(CircularityViewModel.AxisX, new AxisRange(-1, 1));
            Assert.That(tab.IsDirty, Is.True, "目盛");
            vm.Scale.ResetAxes();
            Assert.That(tab.IsDirty, Is.False);

            vm.DeviationScaleText = "7";
            Assert.That(tab.IsDirty, Is.True, "偏差スケール（目盛）");
            vm.DeviationScaleText = "50";
            Assert.That(tab.IsDirty, Is.False);

            vm.SetColumn(0, 1);
            Assert.That(tab.IsDirty, Is.True, "解析に使う列");
        }

        [Test]
        public async Task Comparison_IsAnalysisChange_OfPrimaryTab()
        {
            var main = CreateMain();
            var a = await OpenTab(main, LinearityModule.ModuleId, Sample("linsmpl1.csv"));
            var b = await OpenTab(main, LinearityModule.ModuleId, Sample("linsmpl2.csv"));
            Assert.That(await main.SaveWorkspaceAsync(PathOf("w.tpcvw")), Is.True);

            a.SelectedPartner = b;
            Assert.That(a.IsDirty, Is.True, "比べる組み合わせ");
            Assert.That(b.IsDirty, Is.False, "相手のタブの中は変わっていない");

            await main.SaveWorkspaceAsync(PathOf("w.tpcvw"));
            a.Comparison!.SecondaryOffsetText = "3";
            Assert.That(a.IsDirty, Is.True, "ずらし量");
            a.Comparison!.SecondaryOffsetText = "0";
            Assert.That(a.IsDirty, Is.False);

            a.Comparison!.Mode = a.Comparison.Mode == CompareMode.Overlay ? CompareMode.SideBySide : CompareMode.Overlay;
            Assert.That(a.IsDirty, Is.True, "比べ方");
        }

        [Test]
        public async Task SeriesVisibility_IsNotCounted()
        {
            var main = CreateMain();
            var tab = await OpenTab(main, ServoResponseModule.ModuleId, Sample("servosmpl1.csv"));
            Assert.That(await main.SaveWorkspaceAsync(PathOf("w.tpcvw")), Is.True);

            ((ServoResponseViewModel)tab.ViewModel).Series1Visible = false;

            Assert.That(main.HasUnsavedChanges, Is.False, "第 1 列・第 2 列の表示・非表示は数えない（contracts/state-file.md）");
        }

        [Test]
        public async Task SavingAnalysisFile_ClearsOnlyThatAnalysis()
        {
            var main = CreateMain();
            var a = await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl1.csv"));
            var b = await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            ((CircularityViewModel)a.ViewModel).RadiusText = "1";
            ((CircularityViewModel)b.ViewModel).RadiusText = "2";
            Assert.That(main.IsWorkspaceDirty, Is.True);

            Assert.That(await main.SaveAnalysisAsync(a, PathOf("a.tpcva")), Is.True);

            Assert.That(a.IsDirty, Is.False);
            Assert.That(b.IsDirty, Is.True);
            Assert.That(main.IsWorkspaceDirty, Is.True, "作業全体の印は、作業全体の保存でだけ消える");

            Assert.That(await main.SaveWorkspaceAsync(PathOf("w.tpcvw")), Is.True);
            Assert.That(a.IsDirty || b.IsDirty || main.IsWorkspaceDirty, Is.False);
        }

        [Test]
        public async Task WorkspaceChanges_OpenCloseTabs_LoadReplaceData_EditRoles()
        {
            var main = CreateMain();
            Assert.That(main.HasUnsavedChanges, Is.False, "起動した直後");

            var tab = main.OpenAnalysis(LinearityModule.ModuleId);
            Assert.That(main.IsWorkspaceDirty, Is.True, "タブを開く");
            await main.SaveWorkspaceAsync(PathOf("w.tpcvw"));

            await main.OpenCsvAsync(Sample("linsmpl1.csv"));
            Assert.That(main.IsWorkspaceDirty, Is.True, "タブに CSV を読み込む");
            await main.SaveWorkspaceAsync(PathOf("w.tpcvw"));

            await main.OpenCsvAsync(Sample("linsmpl2.csv"));
            Assert.That(main.IsWorkspaceDirty, Is.True, "置き換える");
            await main.SaveWorkspaceAsync(PathOf("w.tpcvw"));

            var editor = tab.ViewModel.CreateColumnRolesEditor()!;
            // linsmpl2.csv の 1 列目は初めから 機械位置[TASK0_AX1] なので、別の項目に直す
            editor.Rows[0].Item = ItemKind.CommandPosition;
            Assert.That(editor.Apply(), Is.True);
            Assert.That(main.IsWorkspaceDirty, Is.True, "列の役割を直す");
            await main.SaveWorkspaceAsync(PathOf("w.tpcvw"));

            main.Host.Close(tab);
            Assert.That(main.IsWorkspaceDirty, Is.True, "タブを閉じる");
        }

        [Test]
        public async Task Close_WithoutChanges_DoesNotAsk()
        {
            var unsaved = new FakeUnsaved();
            var (main, _, _) = await SavedCircle(unsaved);

            Assert.That(await main.ConfirmCloseAsync(), Is.True);
            Assert.That(unsaved.Asked, Is.Empty);
        }

        [Test]
        public async Task Close_Cancel_DoesNotClose()
        {
            var unsaved = new FakeUnsaved { Answer = UnsavedChangesChoice.Cancel };
            var (main, _, vm) = await SavedCircle(unsaved);
            vm.RadiusText = "1";

            Assert.That(await main.ConfirmCloseAsync(), Is.False);
            Assert.That(unsaved.Asked, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Close_Discard_Closes()
        {
            var unsaved = new FakeUnsaved { Answer = UnsavedChangesChoice.Discard };
            var (main, _, vm) = await SavedCircle(unsaved);
            vm.RadiusText = "1";

            Assert.That(await main.ConfirmCloseAsync(), Is.True);
            Assert.That(vm.RadiusText, Is.EqualTo("1"), "保存しない");
        }

        [Test]
        public async Task Close_Save_SavesToWorkspaceFile()
        {
            var unsaved = new FakeUnsaved { Answer = UnsavedChangesChoice.Save };
            var (main, _, vm) = await SavedCircle(unsaved);
            vm.RadiusText = "1";

            Assert.That(await main.ConfirmCloseAsync(), Is.True);
            Assert.That(main.HasUnsavedChanges, Is.False, "作業全体のファイルに保存した");
        }

        [Test]
        public async Task Close_Save_WithoutName_AsksForFile_AndCancelKeepsOpen()
        {
            var unsaved = new FakeUnsaved { Answer = UnsavedChangesChoice.Save };
            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs, unsaved: unsaved);
            await OpenTab(main, LinearityModule.ModuleId, Sample("linsmpl1.csv"));

            // 保存先を選ぶ画面で取り消すと、閉じない
            Assert.That(await main.ConfirmCloseAsync(), Is.False);
            Assert.That(dialogs.SaveRequests.Single().Kind, Is.EqualTo(StateFileKind.Workspace));

            // 選べば保存して閉じる
            dialogs.Picks.Enqueue(PathOf("new.tpcvw"));
            Assert.That(await main.ConfirmCloseAsync(), Is.True);
            Assert.That(File.Exists(PathOf("new.tpcvw")), Is.True);
        }

        [Test]
        public async Task Close_Save_Failure_KeepsOpen()
        {
            var unsaved = new FakeUnsaved { Answer = UnsavedChangesChoice.Save };
            var dialogs = new FakeFileDialogs();
            var main = CreateMain(dialogs: dialogs, unsaved: unsaved);
            await OpenTab(main, LinearityModule.ModuleId, Sample("linsmpl1.csv"));
            dialogs.Picks.Enqueue(Path.Combine(_folder, "missing", "x.tpcvw"));

            Assert.That(await main.ConfirmCloseAsync(), Is.False, "保存に失敗したら閉じない");
        }

        [Test]
        public async Task Dialog_ListsUnsavedAnalysesAndDataFiles()
        {
            var unsaved = new FakeUnsaved { Answer = UnsavedChangesChoice.Cancel };
            var main = CreateMain(unsaved: unsaved);
            var a = await OpenTab(main, LinearityModule.ModuleId, Sample("linsmpl1.csv"));
            await OpenTab(main, CircularityModule.ModuleId, Sample("cirsmpl2.csv"));
            await main.SaveWorkspaceAsync(PathOf("w.tpcvw"));
            ((LinearityViewModel)a.ViewModel).RangeEndText = "10";

            await main.ConfirmCloseAsync();

            var asked = unsaved.Asked.Single();
            Assert.That(asked.Purpose, Is.EqualTo(UnsavedChangesPurpose.Close));
            var item = asked.Items.Single();
            Assert.That(item, Does.Contain(Strings.Analysis_Linearity).And.Contain("linsmpl1.csv"));
        }

        [Test]
        public async Task OpeningWorkspaceFile_UsesSameConfirmation()
        {
            var other = CreateMain();
            await OpenTab(other, ServoResponseModule.ModuleId, Sample("servosmpl1.csv"));
            string file = PathOf("other.tpcvw");
            await other.SaveWorkspaceAsync(file);

            var unsaved = new FakeUnsaved { Answer = UnsavedChangesChoice.Cancel };
            var (main, tab, vm) = await SavedCircle(unsaved);
            vm.RadiusText = "1";

            Assert.That(await main.OpenStateFileAsync(file), Is.False, "キャンセルなら開かない");
            Assert.That(main.Host.Tabs.Single(), Is.SameAs(tab));
            Assert.That(unsaved.Asked.Single().Purpose, Is.EqualTo(UnsavedChangesPurpose.OpenWorkspace));

            unsaved.Answer = UnsavedChangesChoice.Discard;
            Assert.That(await main.OpenStateFileAsync(file), Is.True);
            Assert.That(main.Host.Tabs.Single().Module.Id, Is.EqualTo(ServoResponseModule.ModuleId));
        }

        [Test]
        public async Task OpeningAnalysisFile_DoesNotAsk()
        {
            var other = CreateMain();
            var t = await OpenTab(other, ServoResponseModule.ModuleId, Sample("servosmpl1.csv"));
            string file = PathOf("one.tpcva");
            await other.SaveAnalysisAsync(t, file);

            var unsaved = new FakeUnsaved { Answer = UnsavedChangesChoice.Cancel };
            var (main, _, vm) = await SavedCircle(unsaved);
            vm.RadiusText = "1";

            Assert.That(await main.OpenStateFileAsync(file), Is.True);
            Assert.That(unsaved.Asked, Is.Empty, "解析ごとのファイルは加えるだけなので確かめない");
            Assert.That(main.Host.Tabs.Count, Is.EqualTo(2));
        }
    }
}
