using System.Windows;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.App.Views
{
    /// <summary>保存していない変更の確認（T108。FR-039a）。選んだものは <see cref="Choice"/>（閉じたらキャンセル）。</summary>
    public partial class UnsavedChangesDialog : Window
    {
        public UnsavedChangesDialog(UnsavedChangesViewModel changes)
        {
            InitializeComponent();
            DataContext = changes;
        }

        public UnsavedChangesChoice Choice { get; private set; } = UnsavedChangesChoice.Cancel;

        private void OnSave(object sender, RoutedEventArgs e) => CloseWith(UnsavedChangesChoice.Save);

        private void OnDiscard(object sender, RoutedEventArgs e) => CloseWith(UnsavedChangesChoice.Discard);

        private void OnCancel(object sender, RoutedEventArgs e) => CloseWith(UnsavedChangesChoice.Cancel);

        private void CloseWith(UnsavedChangesChoice choice)
        {
            Choice = choice;
            Close();
        }
    }
}
