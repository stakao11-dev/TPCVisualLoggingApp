using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using TpcVisualLogging.App.Views;
using TpcVisualLogging.ViewModels.Shell;
using Wpf.Ui.Controls;

namespace TpcVisualLogging.App
{
    /// <summary>主の窓（T036。ADR-008 の案 E）。</summary>
    public partial class MainWindow : FluentWindow
    {
        private bool _closeConfirmed;
        private bool _confirming;

        public MainWindow()
        {
            InitializeComponent();
        }

        /// <summary>「ファイル」→「終了」。右上の × と同じく、窓を閉じる（閉じる前の確認は <see cref="OnClosing"/>）。</summary>
        private void OnExit(object sender, RoutedEventArgs e) => Close();

        /// <summary>
        /// 閉じる前に、保存していない変更があれば確かめる（T108。FR-039a、data-model §3「閉じるときの確認」）。
        /// 確認と保存は閉じる処理の外で行い（閉じる処理の中では窓を閉じ直せないため）、閉じてよければもう一度閉じる。
        /// </summary>
        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (e.Cancel || _closeConfirmed || !(DataContext is MainViewModel vm) || !vm.HasUnsavedChanges)
            {
                return;
            }

            e.Cancel = true;
            if (!_confirming)
            {
                _confirming = true;
                Dispatcher.BeginInvoke(DispatcherPriority.Normal, new System.Action(() => ConfirmAndClose(vm)));
            }
        }

        private async void ConfirmAndClose(MainViewModel vm)
        {
            try
            {
                if (await vm.ConfirmCloseAsync().ConfigureAwait(true))
                {
                    _closeConfirmed = true;
                    Close();
                }
            }
            finally
            {
                _confirming = false;
            }
        }

        /// <summary>「ヘルプ」→「TPC-Excel との違い」（T060。画面だけの処理）。</summary>
        private void OnShowParityDifferences(object sender, RoutedEventArgs e)
        {
            new ParityDifferencesDialog { Owner = this }.ShowDialog();
        }
    }
}
