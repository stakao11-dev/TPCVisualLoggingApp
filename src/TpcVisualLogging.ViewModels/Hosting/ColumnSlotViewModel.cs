using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using TpcVisualLogging.Data;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>
    /// 解析に使う列の枠 1 つ（例: X、Y）の選択（T076。FR-015）。画面の <c>Analysis.Columns.&lt;枠の名前&gt;</c>。
    /// 選んだ列は解析のタブの ViewModel が持ち、この部品はそれを読み書きするだけ。
    /// </summary>
    public sealed class ColumnSlotViewModel : ObservableObject
    {
        private readonly AnalysisViewModelBase _owner;
        private readonly int _slot;

        internal ColumnSlotViewModel(AnalysisViewModelBase owner, int slot, string name)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
            _slot = slot;
            Name = name;
        }

        /// <summary>枠の名前（AutomationId に使う）。</summary>
        public string Name { get; }

        /// <summary>枠の画面の名前（例: 「X 軸」）。</summary>
        public string Label
        {
            get
            {
                string key = "Slot_" + Name;
                string text = Text.Get(key);
                return text == key ? Name : text;
            }
        }

        /// <summary>選べる列（10 進の列だけ。位置でない列や 16 進・日時の列は解析に使えない）。</summary>
        public IReadOnlyList<ColumnOption> Options => _owner.ColumnOptions;

        /// <summary>選んだ列の番号（0 始まり）。選んでいなければ null。</summary>
        public int? SelectedIndex
        {
            get => _owner.SelectedColumns[_slot];
            set => _owner.SetColumn(_slot, value);
        }

        internal void Refresh()
        {
            OnPropertyChanged(nameof(Options));
            OnPropertyChanged(nameof(SelectedIndex));
        }
    }

    /// <summary>解析に使う列の選択肢の 1 つ。</summary>
    public sealed class ColumnOption
    {
        public ColumnOption(Column column)
        {
            if (column == null)
            {
                throw new ArgumentNullException(nameof(column));
            }

            Index = column.Index;
            Label = ColumnRoleText.OptionLabel(column);
        }

        public int Index { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }
}
