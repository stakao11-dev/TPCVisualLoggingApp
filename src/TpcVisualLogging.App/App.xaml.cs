using System.Windows;
using TpcVisualLogging.App.Composition;

namespace TpcVisualLogging.App
{
    /// <summary>アプリの入口。起動時の組み立ては <see cref="Bootstrapper"/> で行う（T035）。</summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            Bootstrapper.ConfigureCulture();
            Bootstrapper.RegisterAnalysisViews(this);

            var window = new MainWindow
            {
                DataContext = Bootstrapper.CreateMainViewModel(),
            };
            MainWindow = window;
            window.Show();
        }
    }
}
