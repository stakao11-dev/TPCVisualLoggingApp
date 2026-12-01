using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.UnitTests.Support;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Shell;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 解析に使う列の自動の選択と、列の役割の手直し（T070。User Story 2 の受け入れ条件 4〜7、FR-006、FR-015、data-model §2）。
    /// </summary>
    [TestFixture]
    public class ColumnSelectionTests
    {
        private static Dataset Logging(string file)
        {
            var r = new CsvImporter(RepoPaths.LoggingSample(file)).LoadAsync(null, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(r.IsSuccess, Is.True);
            return r.Dataset!;
        }

        private static Dataset FromText(string text)
        {
            EncodingSetup.Register();
            using var stream = new System.IO.MemoryStream(new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(text)).ToArray());
            var r = CsvImporter.Import(stream, "test.csv", null, CancellationToken.None);
            Assert.That(r.IsSuccess, Is.True);
            return r.Dataset!;
        }

        [TestCase(CircularityModule.ModuleId, "tpc_6ch_sample.csv", 4, 5)]
        [TestCase(LinearityModule.ModuleId, "tpc_6ch_sample.csv", 4, 5)]
        [TestCase(CircularityModule.ModuleId, "tpc_9ch_sample(en).csv", 2, 3)]
        [TestCase(ServoResponseModule.ModuleId, "tpc_6ch_sample.csv", 2, 4)]
        [TestCase(ServoResponseModule.ModuleId, "tpc_9ch_sample(en).csv", 0, 2)]
        public void MultiColumn_SelectsByRole(string moduleId, string file, int first, int second)
        {
            var vm = Create<AnalysisViewModelBase>(moduleId, Logging(file));

            Assert.That(vm.SelectedColumns, Is.EqualTo(new int?[] { first, second }),
                "真円・直線は X 軸と Y 軸の機械位置、サーボは同じ軸の指令位置と機械位置（軸の番号が小さいほう）");
            Assert.That(vm.NeedsColumnSelection, Is.False);
        }

        [Test]
        public void SmallerAxisNumbersAreChosen_RegardlessOfOrder()
        {
            var d = FromText(
                "CH01:機械位置(DEC) [TASK0;AX3] , CH02:機械位置(DEC) [TASK0;AX2] , CH03:機械位置(DEC) [TASK0;AX1] , CH04:指令位置(DEC) [TASK0;AX2]\r\n" +
                "1 , 2 , 3 , 4\r\n");

            Assert.That(Create<AnalysisViewModelBase>(CircularityModule.ModuleId, d).SelectedColumns, Is.EqualTo(new int?[] { 2, 1 }));
            Assert.That(Create<AnalysisViewModelBase>(ServoResponseModule.ModuleId, d).SelectedColumns, Is.EqualTo(new int?[] { 3, 1 }),
                "AX1 には指令位置がないので、指令位置と機械位置がそろう AX2");
        }

        [Test]
        public void Selection_CanBeChangedByUser()
        {
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, Logging("tpc_6ch_sample.csv"));

            vm.ColumnSlots[0].SelectedIndex = 0;

            Assert.That(vm.SelectedColumns, Is.EqualTo(new int?[] { 0, 5 }));
            Assert.That(vm.ColumnSlots[0].SelectedIndex, Is.EqualTo(0));
        }

        [Test]
        public void Options_AreDecimalColumnsOnly()
        {
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, Logging("tpc_9ch_sample.csv"));

            Assert.That(vm.ColumnOptions.Select(o => o.Index), Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5 }), "16 進・日時の列は解析に使えない");
            Assert.That(vm.ColumnOptions[2].Label, Is.EqualTo("CH03:機械位置(DEC) [TASK0;AX1]"), "説明行の文字はそのまま出す（FR-046）");
            Assert.That(vm.ColumnSlots.Select(s => s.Name), Is.EqualTo(new[] { "X", "Y" }));
        }

        [Test]
        public void NoPairOfMachinePositions_AsksUserToSelect()
        {
            // 2ch(en) は AX1 の指令位置と AX2 の機械位置。真円に使える機械位置が 2 軸そろわない
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, Logging("tpc_2ch_sample(en).csv"));

            Assert.That(vm.SelectedColumns, Is.EqualTo(new int?[] { null, null }));
            Assert.That(vm.NeedsColumnSelection, Is.True, "「列を選んでください」の状態で始まる（FR-015）");

            var servo = Create<AnalysisViewModelBase>(ServoResponseModule.ModuleId, Logging("tpc_2ch_sample(en).csv"));
            Assert.That(servo.NeedsColumnSelection, Is.True, "同じ軸の指令位置と機械位置がない");
        }

        [Test]
        public async System.Threading.Tasks.Task NeedsColumnSelection_RunReportsColumnsNotSelected()
        {
            var vm = Create<CircularityViewModel>(CircularityModule.ModuleId, Logging("tpc_2ch_sample(en).csv"));
            vm.RadiusText = "1000";
            vm.CenterXText = "0";
            vm.CenterYText = "0";

            await vm.RunAsync();

            Assert.That(vm.HasApplied, Is.False);
            Assert.That(vm.ValidationErrors.Select(e => e.Code), Does.Contain(TpcVisualLogging.Analysis.Common.SettingsErrorCode.ColumnsNotSelected));
        }

        [Test]
        public void NoHeaderThreeColumns_FirstAndSecondAreSelected()
        {
            var vm = Create<AnalysisViewModelBase>(LinearityModule.ModuleId, FromText("1 , 2 , 3\r\n4 , 5 , 6\r\n"));

            Assert.That(vm.SelectedColumns, Is.EqualTo(new int?[] { 0, 1 }), "TPC-Excel と同じく 1 列目と 2 列目（受け入れ条件 7）");
            Assert.That(vm.CreateColumnRolesEditor()!.Rows.Select(r => r.Item), Is.All.EqualTo(ItemKind.Unknown));
            Assert.That(vm.ColumnRolesSummary, Is.EqualTo(Text.Format("ColumnRoles_SummaryUnknown", 3, 3)));
        }

        [Test]
        public void EditingRole_AppliedOnlyOnOk_AndMarksEditedByUser()
        {
            var d = FromText("1 , 2 , 3\r\n4 , 5 , 6\r\n");
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, d);
            var editor = vm.CreateColumnRolesEditor()!;
            var row = editor.Rows[2];

            row.Item = ItemKind.MachinePosition;
            row.TaskText = "0";
            row.AxisText = "3";

            Assert.That(row.IsChanged, Is.True, "直した行は色を変える");
            Assert.That(d.Columns[2].Role.Item, Is.EqualTo(ItemKind.Unknown), "「OK」を押すまでデータは変えない（#11、#13）");

            Assert.That(editor.Apply(), Is.True);

            Assert.That(d.Columns[2].RoleEditedByUser, Is.True, "役割を直すと印が付く（FR-006）");
            Assert.That(d.Columns[2].Role, Is.EqualTo(new ColumnRole(ItemKind.MachinePosition, 0, 3)));
            Assert.That(d.Columns[0].RoleEditedByUser, Is.False, "直していない列には印を付けない");
            Assert.That(vm.ColumnOptions[2].Label, Does.Contain("AX3"), "説明行のない列は、直した役割を選択肢の名前に添える");
            Assert.That(vm.SelectedColumns, Is.EqualTo(new int?[] { 0, 1 }), "選んである列は、役割を直しても変えない");
        }

        [Test]
        public void CancelledEditor_ChangesNothing()
        {
            var d = Logging("tpc_6ch_sample.csv");
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, d);
            var editor = vm.CreateColumnRolesEditor()!;

            editor.Rows[4].AxisText = "7";
            // 「キャンセル」は Apply を呼ばずに閉じる

            Assert.That(d.Columns[4].Role.Axis, Is.EqualTo(1));
            Assert.That(d.Columns.Any(c => c.RoleEditedByUser), Is.False);
            Assert.That(vm.CreateColumnRolesEditor()!.Rows[4].AxisText, Is.EqualTo("1"), "次に開いたときは今の役割から始める");
        }

        [Test]
        public void EditingRole_InvalidNumber_IsNotApplied()
        {
            var d = Logging("tpc_6ch_sample.csv");
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, d);
            var editor = vm.CreateColumnRolesEditor()!;

            editor.Rows[4].AxisText = "x";

            Assert.That(editor.Rows[4].HasInputError, Is.True);
            Assert.That(editor.HasInputError, Is.True);
            Assert.That(editor.Apply(), Is.False, "入力欄に誤りがあれば閉じない");
            Assert.That(d.Columns[4].Role.Axis, Is.EqualTo(1));
            Assert.That(d.Columns[4].RoleEditedByUser, Is.False);
        }

        [Test]
        public void EditingRoles_CompletesMissingSelection()
        {
            // 2ch(en) の AX1 の指令位置を機械位置に直すと、機械位置が 2 軸そろい、真円の列が選ばれる
            var d = Logging("tpc_2ch_sample(en).csv");
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, d);
            Assert.That(vm.NeedsColumnSelection, Is.True);
            var editor = vm.CreateColumnRolesEditor()!;

            editor.Rows[0].Item = ItemKind.MachinePosition;
            editor.Apply();

            Assert.That(vm.SelectedColumns, Is.EqualTo(new int?[] { 0, 1 }));
            Assert.That(vm.NeedsColumnSelection, Is.False);
            Assert.That(vm.ColumnSlots.Select(s => s.NeedsReview), Is.All.False);
        }

        [Test]
        public void EditingRoleOfSelectedColumn_KeepsSelectionAndMarksSlots()
        {
            // 9ch(en) の真円は CH03（AX1）と CH04（AX2）。CH03 の軸を 5 に直すと、役割から選ぶ列は CH04、CH03 の順に変わる
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, Logging("tpc_9ch_sample(en).csv"));
            var options = vm.ColumnOptions;
            var editor = vm.CreateColumnRolesEditor()!;

            editor.Rows[2].AxisText = "5";
            editor.Apply();

            Assert.That(vm.SelectedColumns, Is.EqualTo(new int?[] { 2, 3 }), "選んである列は外さない（#11）");
            Assert.That(vm.ColumnSlots.Select(s => s.NeedsReview), Is.All.True, "役割から選ぶ列と違うようになった枠には印を付ける（#11）");
            Assert.That(vm.ColumnOptions, Is.SameAs(options), "選択肢は作り直さない（画面の選択が外れないように。#11）");
            Assert.That(options[2].Label, Does.Contain("AX5"));

            vm.ColumnSlots[0].SelectedIndex = 3;
            Assert.That(vm.ColumnSlots[0].NeedsReview, Is.False, "利用者が選び直すと印は消える");
        }

        [Test]
        public void SlotIgnoresNullWrittenBackByView()
        {
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, Logging("tpc_6ch_sample.csv"));

            vm.ColumnSlots[0].SelectedIndex = null;

            Assert.That(vm.SelectedColumns, Is.EqualTo(new int?[] { 4, 5 }), "画面の部品が「選んでいない」を書き戻しても外さない（#11）");
        }

        [Test]
        public void Editor_ShowsUsageAndUsedColumns()
        {
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, Logging("tpc_9ch_sample(en).csv"));
            var editor = vm.CreateColumnRolesEditor()!;

            Assert.That(editor.UsageText, Is.EqualTo(Text.Get("ColumnUsage_MachinePair")), "この解析が使う項目を書く（#14）");
            Assert.That(editor.Rows.Where(r => r.IsUsed).Select(r => r.Index), Is.EqualTo(new[] { 2, 3 }));
            Assert.That(editor.Rows[2].UsedAs, Is.EqualTo(Text.Format("ColumnRoles_UsedAs", Text.Get("Slot_X"))));
        }

        [Test]
        public void Editor_ItemOptionsDependOnValueKind()
        {
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId, Logging("tpc_9ch_sample(en).csv"));
            var rows = vm.CreateColumnRolesEditor()!.Rows;

            Assert.That(rows[0].ItemOptions.Select(o => o.Item), Is.EqualTo(new[]
            {
                ItemKind.CommandPosition, ItemKind.MachinePosition, ItemKind.VirtualCommandPosition, ItemKind.Unknown,
            }), "10 進の列は位置の項目（#14）");
            Assert.That(rows[6].ItemOptions.Select(o => o.Item), Is.EqualTo(new[] { ItemKind.AxisStatus, ItemKind.Unknown }), "16 進の列");
            Assert.That(rows[8].ItemOptions.Select(o => o.Item), Is.EqualTo(new[] { ItemKind.Clock, ItemKind.Unknown }), "日時の列");
        }

        [Test]
        public void UnknownItem_ShowsOriginalName()
        {
            var vm = Create<AnalysisViewModelBase>(CircularityModule.ModuleId,
                FromText("CH01:機械位置(DEC) [TASK0;AX1] , CH02:Foo(DEC) [TASK0;AX2]\r\n1 , 2\r\n"));

            var row = vm.CreateColumnRolesEditor()!.Rows[1];
            Assert.That(row.IsUnknown, Is.True, "対応表にない項目名は「不明な項目」（受け入れ条件 6）");
            Assert.That(row.Name, Is.EqualTo("CH02:Foo(DEC) [TASK0;AX2]"));
            Assert.That(ColumnRoleText.ItemName(ItemKind.Unknown, "Foo"), Does.Contain("Foo"));
            Assert.That(vm.ColumnRolesSummary, Is.EqualTo(Text.Format("ColumnRoles_SummaryUnknown", 2, 1)));
        }
    }
}
