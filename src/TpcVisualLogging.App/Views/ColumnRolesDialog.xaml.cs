using System.Windows;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.App.Views
{
    /// <summary>列の役割の画面（T076。MVP の確認 #12〜#14）。「OK」で反映し、入力欄に誤りがあれば閉じない。</summary>
    public partial class ColumnRolesDialog : Window
    {
        private readonly ColumnRolesViewModel _viewModel;

        public ColumnRolesDialog(ColumnRolesViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnOk(object sender, RoutedEventArgs e)
        {
            if (_viewModel.Apply())
            {
                DialogResult = true;
            }
        }
    }
}
