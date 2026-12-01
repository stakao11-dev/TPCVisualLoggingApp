using System.Collections.Generic;
using System.Windows;
using Microsoft.Win32;
using TpcVisualLogging.App.Views;
using TpcVisualLogging.ViewModels;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.App.Services
{
    /// <summary>ファイルを選ぶ画面と知らせの画面（ViewModel からはインターフェイスで呼ぶ）。</summary>
    public sealed class AppDialogs : IFileDialogService, IMessageService, IConfirmService
    {
        public bool Confirm(string title, string message) =>
            MessageBox.Show(Application.Current?.MainWindow!, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

        public string? PickCsvToOpen()
        {
            var dialog = new OpenFileDialog
            {
                Filter = Text.Get("FileFilter_Csv"),
                CheckFileExists = true,
                Multiselect = false,
            };
            return dialog.ShowDialog(Application.Current?.MainWindow) == true ? dialog.FileName : null;
        }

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
    }
}
