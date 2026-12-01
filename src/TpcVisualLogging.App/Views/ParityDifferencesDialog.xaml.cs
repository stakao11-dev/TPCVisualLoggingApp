using System.Windows;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.App.Views
{
    /// <summary>「ヘルプ」→「TPC-Excel との違い」（T060）。</summary>
    public partial class ParityDifferencesDialog : Window
    {
        public ParityDifferencesDialog()
        {
            InitializeComponent();
            DataContext = new ParityDifferencesViewModel();
        }

        private void OnClose(object sender, RoutedEventArgs e) => Close();
    }
}
