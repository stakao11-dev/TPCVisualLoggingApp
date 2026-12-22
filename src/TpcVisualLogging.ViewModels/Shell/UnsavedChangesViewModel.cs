using System;
using System.Collections.Generic;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>何をしようとして確かめるか（data-model §3「閉じるときの確認」）。</summary>
    public enum UnsavedChangesPurpose
    {
        /// <summary>アプリを閉じる。</summary>
        Close,

        /// <summary>作業全体のファイルを開く（今の作業を置き換える）。</summary>
        OpenWorkspace,
    }

    /// <summary>確認の画面で選んだもの。</summary>
    public enum UnsavedChangesChoice
    {
        /// <summary>保存して閉じる（開く）。保存は作業全体のファイルに行う。</summary>
        Save,

        /// <summary>保存しないで閉じる（開く）。</summary>
        Discard,

        /// <summary>キャンセル（閉じない・開かない）。</summary>
        Cancel,
    }

    /// <summary>
    /// 保存していない変更の確認の画面（T107。FR-039a、ADR-014、User Story 5 の受け入れ条件 8〜10）。
    /// 保存していない解析の名前とデータのファイル名を並べる。
    /// </summary>
    public sealed class UnsavedChangesViewModel
    {
        public UnsavedChangesViewModel(UnsavedChangesPurpose purpose, IReadOnlyList<string> items)
        {
            Purpose = purpose;
            Items = items ?? throw new ArgumentNullException(nameof(items));
        }

        public UnsavedChangesPurpose Purpose { get; }

        /// <summary>保存していない解析（「解析の名前 - データのファイル名」）と、作業全体の変更があればその行。</summary>
        public IReadOnlyList<string> Items { get; }

        public string Title => Text.Get("Unsaved_Title");

        public string Message => Text.Get(Purpose == UnsavedChangesPurpose.Close ? "Unsaved_Message_Close" : "Unsaved_Message_Open");

        public string SaveLabel => Text.Get(Purpose == UnsavedChangesPurpose.Close ? "Unsaved_SaveAndClose" : "Unsaved_SaveAndOpen");

        public string DiscardLabel => Text.Get(Purpose == UnsavedChangesPurpose.Close ? "Unsaved_DiscardAndClose" : "Unsaved_DiscardAndOpen");

        public string CancelLabel => Text.Get("Cancel");
    }
}
