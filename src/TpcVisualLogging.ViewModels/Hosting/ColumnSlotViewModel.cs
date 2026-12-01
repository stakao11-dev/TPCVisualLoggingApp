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
        private bool _needsReview;

        internal ColumnSlotViewModel(AnalysisViewModelBase owner, int slot, string name)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
            _slot = slot;
            Name = name;
        }

        /// <summary>枠の名前（AutomationId に使う）。</summary>
        public string Name { get; }

        /// <summary>枠の画面の名前（例: 「X」）。</summary>
        public string Label
        {
            get
            {
                string key = "Slot_" + Name;
                string text = Text.Get(key);
                return text == key ? Name : text;
            }
        }

        /// <summary>選べる列（10 進の列だけ。16 進・日時の列は解析に使えない）。データを読み込むまで同じ一覧を使い続ける（#11）。</summary>
        public IReadOnlyList<ColumnOption> Options => _owner.ColumnOptions;

        /// <summary>選んだ列の番号（0 始まり）。選んでいなければ null。利用者が選び直すと、確かめてほしい印は消える。</summary>
        public int? SelectedIndex
        {
            get => _owner.SelectedColumns[_slot];
            set
            {
                if (value == _owner.SelectedColumns[_slot])
                {
                    return;
                }

                // 画面の部品が一覧の入れ替えなどで「選んでいない」を書き戻しても、選んでいた列は外さない（#11）
                if (!value.HasValue && _owner.SelectedColumns[_slot].HasValue)
                {
                    OnPropertyChanged();
                    return;
                }

                NeedsReview = false;
                _owner.SetColumn(_slot, value);
            }
        }

        /// <summary>
        /// 列の役割を直した結果、役割から選ぶ列とこの枠の列が違うようになった（MVP の確認 #11）。
        /// 選んである列は変えず、色を変えて知らせる。利用者が選び直すか、もう一度データを読み込むと消える。
        /// </summary>
        public bool NeedsReview
        {
            get => _needsReview;
            internal set => SetProperty(ref _needsReview, value);
        }

        internal void Refresh()
        {
            OnPropertyChanged(nameof(Options));
            OnPropertyChanged(nameof(SelectedIndex));
        }
    }

    /// <summary>解析に使う列の選択肢の 1 つ。役割を直したら、同じ選択肢のまま名前だけを変える（#11）。</summary>
    public sealed class ColumnOption : ObservableObject
    {
        private readonly Column _column;
        private string _label;

        public ColumnOption(Column column)
        {
            _column = column ?? throw new ArgumentNullException(nameof(column));
            _label = ColumnRoleText.OptionLabel(column);
        }

        public int Index => _column.Index;

        public string Label
        {
            get => _label;
            private set => SetProperty(ref _label, value);
        }

        internal void RefreshLabel() => Label = ColumnRoleText.OptionLabel(_column);

        public override string ToString() => Label;
    }
}
