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
        /// <summary>
        /// テストのときの初期フォルダ（環境変数 TPCVL_INITIAL_DIR。contracts/user-settings.md）。
        /// ないとき、空のとき、フォルダがないときは null（初期フォルダを指定しない）。
        /// </summary>
        private static string? TestInitialDirectory =>
            System.Environment.GetEnvironmentVariable("TPCVL_INITIAL_DIR") is { Length: > 0 } dir && System.IO.Directory.Exists(dir)
                ? dir
                : null;

        public string? PickCsvToOpen()
        {
            var dialog = new OpenFileDialog
            {
                Filter = Text.Get("FileFilter_Csv"),
                CheckFileExists = true,
                Multiselect = false,
            };
            ApplyTestInitialDirectory(dialog);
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
            ApplyTestInitialDirectory(dialog);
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
            ApplyTestInitialDirectory(dialog);

            // 名前を付けて保存で今のファイルを渡されたら、その場所を開いて名前を出す（MVP の確認 #36）
            if (System.IO.Path.IsPathRooted(suggestedFileName))
            {
                dialog.InitialDirectory = System.IO.Path.GetDirectoryName(suggestedFileName);
                dialog.FileName = System.IO.Path.GetFileName(suggestedFileName);
            }

            return dialog.ShowDialog(Application.Current?.MainWindow) == true ? dialog.FileName : null;
        }

        private static void ApplyTestInitialDirectory(FileDialog dialog)
        {
            if (TestInitialDirectory is { } dir)
            {
                dialog.InitialDirectory = dir;
            }
        }

        private static string Filter(StateFileKind kind) =>
            Text.Get(kind == StateFileKind.Workspace ? "FileFilter_Workspace" : "FileFilter_Analysis");
    }
}
