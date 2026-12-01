using System.Collections.Generic;
using System.Windows;
using TpcVisualLogging.ViewModels;

namespace TpcVisualLogging.App.Views
{
    /// <summary>CSV を読み込めなかった理由の一覧（T064）。</summary>
    public partial class ImportErrorDialog : Window
    {
        public ImportErrorDialog(string fileName, IReadOnlyList<string> messages)
        {
            InitializeComponent();
            IntroText.Text = Text.Format("Import_Failed_Intro", fileName);
            ErrorList.ItemsSource = messages;
        }

        private void OnClose(object sender, RoutedEventArgs e) => Close();
    }
}
