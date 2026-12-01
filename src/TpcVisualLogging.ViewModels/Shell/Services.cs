using System.Collections.Generic;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>ファイルを選ぶ画面（App の部品が実装する。ViewModel は画面に依存しない）。</summary>
    public interface IFileDialogService
    {
        /// <summary>開く CSV を選ぶ。取り消したら null。</summary>
        string? PickCsvToOpen();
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
}
