using System.Windows;
using TpcVisualLogging.App.Views;
using Wpf.Ui.Controls;

namespace TpcVisualLogging.App
{
    /// <summary>主の窓（T036。ADR-008 の案 E）。</summary>
    public partial class MainWindow : FluentWindow
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        /// <summary>「ヘルプ」→「TPC-Excel との違い」（T060。画面だけの処理）。</summary>
        private void OnShowParityDifferences(object sender, RoutedEventArgs e)
        {
            new ParityDifferencesDialog { Owner = this }.ShowDialog();
        }
    }
}
