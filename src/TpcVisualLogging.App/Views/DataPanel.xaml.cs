using System.Windows;
using System.Windows.Controls;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.App.Views
{
    /// <summary>解析のタブのデータ（「CSV を開く」、ファイル名、解析に使う列、列の役割の画面を開くボタン。ADR-016）。</summary>
    public partial class DataPanel : UserControl
    {
        public DataPanel()
        {
            InitializeComponent();
        }

        /// <summary>「列の役割…」。別の画面を開き、「OK」なら役割を反映する（MVP の確認 #13）。</summary>
        private void OnOpenColumnRoles(object sender, RoutedEventArgs e)
        {
            if (DataContext is not AnalysisViewModelBase vm || vm.CreateColumnRolesEditor() is not { } editor)
            {
                return;
            }

            var dialog = new ColumnRolesDialog(editor) { Owner = Window.GetWindow(this) };
            dialog.ShowDialog();
        }
    }
}
