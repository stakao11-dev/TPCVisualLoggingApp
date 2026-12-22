using System.Collections.Generic;
using TpcVisualLogging.Persistence.StateFile;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>ファイルを選ぶ画面（App の部品が実装する。ViewModel は画面に依存しない）。</summary>
    public interface IFileDialogService
    {
        /// <summary>開く CSV を選ぶ。取り消したら null。</summary>
        string? PickCsvToOpen();

        /// <summary>開く状態のファイル（作業全体 <c>.tpcvw</c> か解析ごと <c>.tpcva</c>）を選ぶ。取り消したら null。</summary>
        string? PickStateFileToOpen(StateFileKind kind);

        /// <summary>状態のファイルの保存先を選ぶ。<paramref name="suggestedFileName"/> は初めに入れておく名前（名前を付けて保存で今のファイルがあれば、その絶対パス。そのときは場所も合わせる）。取り消したら null。</summary>
        string? PickStateFileToSave(StateFileKind kind, string suggestedFileName);
    }

    /// <summary>利用者への知らせ（App の部品が実装する）。</summary>
    public interface IMessageService
    {
        /// <summary>CSV を読み込めなかった理由の一覧を出す（FR-009）。</summary>
        void ShowImportErrors(string fileName, IReadOnlyList<string> messages, int totalCount);

        void ShowMessage(string title, string message);
    }

    /// <summary>はい／いいえで確かめる（タブのデータを置き換える前など。ADR-016）。</summary>
    public interface IConfirmService
    {
        /// <summary>「はい」なら true。</summary>
        bool Confirm(string title, string message);
    }

    /// <summary>保存していない変更の確認の画面（FR-039a。App の部品が実装する）。</summary>
    public interface IUnsavedChangesService
    {
        /// <summary>確認の画面を出し、利用者の選んだものを返す（画面を閉じたらキャンセル）。</summary>
        UnsavedChangesChoice Ask(UnsavedChangesViewModel changes);
    }
}
