using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using TpcVisualLogging.Data;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.App.Composition
{
    /// <summary>
    /// 起動時の組み立て（T035。contracts/analysis-module.md、research R8、R12）。
    /// </summary>
    public static class Bootstrapper
    {
        /// <summary>モック専用の exe（ADR-005）かどうか。ビルドのときに入れた AssemblyMetadata で決まる。</summary>
        public static bool IsMockOnly { get; } = ReadMockOnly();

        /// <summary>
        /// 画面の言語を決める（FR-047）。今は Windows の表示言語に合わせる（"ja" で始まれば日本語、ほかは英語）。
        /// PC の設定からの読み込みは US7（T122）で足す。起動中は変えない。
        /// </summary>
        public static CultureInfo ConfigureCulture()
        {
            // 起動した時点の CurrentUICulture が、利用者の Windows の表示言語
            var windows = CultureInfo.CurrentUICulture;
            var culture = windows.Name.StartsWith("ja", StringComparison.OrdinalIgnoreCase)
                ? CultureInfo.GetCultureInfo("ja-JP")
                : CultureInfo.GetCultureInfo("en-US");

            // 画面の日時の書き方も画面の言語に合わせる（research R8）。ファイルに書く数値はいつも InvariantCulture
            Thread.CurrentThread.CurrentUICulture = culture;
            Thread.CurrentThread.CurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentCulture = culture;
            FrameworkElement.LanguageProperty.OverrideMetadata(
                typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(culture.IetfLanguageTag)));
            return culture;
        }

        /// <summary>
        /// PC に持つ設定（画面の言語の settings.json。US7）の置き場所（contracts/user-settings.md）。既定は %LOCALAPPDATA%\TPCVisualLoggingApp。
        /// 環境変数 TPCVL_SETTINGS_DIR があればそこを使う（E2E のテストが、利用者の設定を書き換えないため）。
        /// </summary>
        public static string SettingsFolder =>
            Environment.GetEnvironmentVariable("TPCVL_SETTINGS_DIR") is { Length: > 0 } dir
                ? dir
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TPCVisualLoggingApp");

        /// <summary>主の窓の ViewModel を作る。解析のモジュールは ViewModels の部品から探す。</summary>
        public static MainViewModel CreateMainViewModel()
        {
            EncodingSetup.Register();
            var registry = AnalysisModuleRegistry.Discover(typeof(MainViewModel).Assembly);
            var dialogs = new Services.AppDialogs();
            return new MainViewModel(registry, new Services.FileDialogService(), dialogs, confirm: dialogs, unsaved: dialogs);
        }

        /// <summary>
        /// [AnalysisView] の付いた画面の部品を探し、ViewModel の型と部品の種類の名前で DataTemplate を登録する（AnalysisPartSelector が使う）。
        /// </summary>
        public static void RegisterAnalysisViews(Application app)
        {
            foreach (var type in typeof(Bootstrapper).Assembly.GetTypes())
            {
                var attr = type.GetCustomAttribute<AnalysisViewAttribute>();
                if (attr == null || !typeof(FrameworkElement).IsAssignableFrom(type))
                {
                    continue;
                }

                var template = new DataTemplate(attr.ViewModelType)
                {
                    VisualTree = new FrameworkElementFactory(type),
                };
                app.Resources[AnalysisViewAttribute.TemplateKey(attr.ViewModelType, attr.Part)] = template;
            }
        }

        private static bool ReadMockOnly()
        {
            var asm = typeof(Bootstrapper).Assembly;
            return asm.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Any(a => a.Key == "TpcVisualLogging.BuildFlavor" && a.Value == "MockOnly");
        }
    }
}
