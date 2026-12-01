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

        /// <summary>「ファイル」→「終了」。右上の × と同じく、窓を閉じる（閉じる前の確認は US5 で Closing に入れる）。</summary>
        private void OnExit(object sender, RoutedEventArgs e) => Close();

        /// <summary>「ヘルプ」→「TPC-Excel との違い」（T060。画面だけの処理）。</summary>
        private void OnShowParityDifferences(object sender, RoutedEventArgs e)
        {
            new ParityDifferencesDialog { Owner = this }.ShowDialog();
        }
    }
}
