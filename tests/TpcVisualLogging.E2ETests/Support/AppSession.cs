using System;
using System.IO;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;
using NUnit.Framework;

namespace TpcVisualLogging.E2ETests.Support
{
    /// <summary>
    /// モック専用の exe を起動して操作する（T039。ADR-013）。起動の前に <see cref="MockOnlyGuard"/> を必ず通す。
    /// 通常の exe（bin/）は起動しない（constitution 原則 I）。部品は AutomationId で探す（contracts/ui-automation.md）。
    /// </summary>
    public sealed class AppSession : IDisposable
    {
        private readonly Application _app;
        private readonly UIA3Automation _automation;

        private AppSession(Application app, UIA3Automation automation, Window window, string settingsFolder)
        {
            _app = app;
            _automation = automation;
            MainWindow = window;
            SettingsFolder = settingsFolder;
        }

        /// <summary>
        /// この起動で使う、PC に持つ設定（画面の言語の settings.json など）の置き場所。利用者の設定（%LOCALAPPDATA%）を書き換えないよう、
        /// 一時フォルダを環境変数 TPCVL_SETTINGS_DIR で渡す（Bootstrapper.SettingsFolder）。
        /// </summary>
        public string SettingsFolder { get; }

        /// <summary>モック専用の exe の場所（scripts/build.ps1 -Configuration E2E の出力）。</summary>
        public static string ExePath => Path.Combine(RepoRoot, "artifacts", "e2e", "TPCVisualLoggingApp.exe");

        /// <summary>リポジトリの根（AGENTS.md のあるフォルダ）。</summary>
        public static string RepoRoot => FindRoot();

        public Window MainWindow { get; }

        /// <summary>起動した exe のプロセスの番号。</summary>
        public int ProcessId => _app.ProcessId;

        /// <summary>exe が終わるまで待つ。終わったら true。</summary>
        public bool WaitForExit(double timeoutSeconds = 10)
        {
            var until = DateTime.UtcNow.AddSeconds(timeoutSeconds);
            while (!_app.HasExited && DateTime.UtcNow < until)
            {
                System.Threading.Thread.Sleep(200);
            }

            return _app.HasExited;
        }

        /// <param name="settingsFolder">PC に持つ設定の置き場所。省略すると、新しい一時フォルダ（起動し直しを確かめるときは同じものを渡す）。</param>
        /// <param name="initialFolder">ファイルを選ぶ画面の初期フォルダ（環境変数 TPCVL_INITIAL_DIR。contracts/user-settings.md）。省略すると渡さない。</param>
        public static AppSession Launch(string? settingsFolder = null, string? initialFolder = null)
        {
            var problems = MockOnlyGuard.Check(ExePath);
            if (problems.Count > 0)
            {
                Assert.Fail("モック専用の exe の確認に通らないので起動しない（ADR-005）:" + Environment.NewLine + string.Join(Environment.NewLine, problems));
            }

            settingsFolder ??= Path.Combine(Path.GetTempPath(), "TpcVisualLoggingE2E", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(settingsFolder);
            var start = new System.Diagnostics.ProcessStartInfo(ExePath) { UseShellExecute = false };
            start.EnvironmentVariables["TPCVL_SETTINGS_DIR"] = settingsFolder;
            if (initialFolder != null)
            {
                start.EnvironmentVariables["TPCVL_INITIAL_DIR"] = initialFolder;
            }
            else
            {
                // E2E を動かす人の環境に入っていても、テストに持ち込まない
                start.EnvironmentVariables.Remove("TPCVL_INITIAL_DIR");
            }
            var app = Application.Launch(start);
            var automation = new UIA3Automation();
            var window = app.GetMainWindow(automation, TimeSpan.FromSeconds(30))
                ?? throw new InvalidOperationException("主の窓が出なかった。");
            return new AppSession(app, automation, window, settingsFolder);
        }

        /// <summary>AutomationId で部品を探す（見つかるまで少し待つ）。</summary>
        public AutomationElement? Find(string automationId, double timeoutSeconds = 10)
        {
            var until = DateTime.UtcNow.AddSeconds(timeoutSeconds);
            while (true)
            {
                var el = MainWindow.FindFirstDescendant(cf => cf.ByAutomationId(automationId));
                if (el != null || DateTime.UtcNow > until)
                {
                    return el;
                }

                System.Threading.Thread.Sleep(200);
            }
        }

        public void Dispose()
        {
            try
            {
                _app.Close();
                if (!_app.HasExited)
                {
                    _app.Kill();
                }
            }
            finally
            {
                _app.Dispose();
                _automation.Dispose();
            }
        }

        private static string FindRoot()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }

            throw new InvalidOperationException("リポジトリの根（AGENTS.md のあるフォルダ）が見つからない。");
        }
    }
}
