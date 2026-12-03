using System.Windows;
using Microsoft.Win32;
using TpcVisualLogging.Persistence.StateFile;
using TpcVisualLogging.ViewModels;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.App.Services
{
    /// <summary>
    /// ファイルを選ぶ画面（T108。ViewModel からは <see cref="IFileDialogService"/> で呼ぶ）。
    /// CSV、作業全体のファイル（.tpcvw）、解析ごとのファイル（.tpcva）。
    /// </summary>
    public sealed class FileDialogService : IFileDialogService
    {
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

        public string? PickStateFileToOpen(StateFileKind kind)
        {
            var dialog = new OpenFileDialog
            {
                Filter = Filter(kind),
                CheckFileExists = true,
                Multiselect = false,
            };
            return dialog.ShowDialog(Application.Current?.MainWindow) == true ? dialog.FileName : null;
        }

        public string? PickStateFileToSave(StateFileKind kind, string suggestedFileName)
        {
            var dialog = new SaveFileDialog
            {
                Filter = Filter(kind),
                FileName = suggestedFileName,
                DefaultExt = StateFileFormat.ExtensionOf(kind),
                AddExtension = true,
                OverwritePrompt = true,
            };
            return dialog.ShowDialog(Application.Current?.MainWindow) == true ? dialog.FileName : null;
        }

        private static string Filter(StateFileKind kind) =>
            Text.Get(kind == StateFileKind.Workspace ? "FileFilter_Workspace" : "FileFilter_Analysis");
    }
}
