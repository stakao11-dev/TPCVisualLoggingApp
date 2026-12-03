using System.Collections.Generic;
using System.Windows;
using TpcVisualLogging.App.Views;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.App.Services
{
    /// <summary>知らせと確かめの画面（ViewModel からはインターフェイスで呼ぶ）。ファイルを選ぶ画面は <see cref="FileDialogService"/>。</summary>
    public sealed class AppDialogs : IMessageService, IConfirmService, IUnsavedChangesService
    {
        public bool Confirm(string title, string message) =>
            MessageBox.Show(Application.Current?.MainWindow!, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

        public void ShowImportErrors(string fileName, IReadOnlyList<string> messages, int totalCount)
        {
            var dialog = new ImportErrorDialog(fileName, messages)
            {
                Owner = Application.Current?.MainWindow,
            };
            dialog.ShowDialog();
        }

        public void ShowMessage(string title, string message)
        {
            MessageBox.Show(Application.Current?.MainWindow!, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        /// <summary>保存していない変更の確認（T108。FR-039a）。画面を閉じたらキャンセル。</summary>
        public UnsavedChangesChoice Ask(UnsavedChangesViewModel changes)
        {
            var dialog = new UnsavedChangesDialog(changes)
            {
                Owner = Application.Current?.MainWindow,
            };
            dialog.ShowDialog();
            return dialog.Choice;
        }
    }
}
