using System;
using System.IO;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using NUnit.Framework;
using TpcVisualLogging.E2ETests.Support;

namespace TpcVisualLogging.E2ETests
{
    /// <summary>
    /// User Story 4 の主な流れ（T088〜T095。受け入れ条件 1、2、4。quickstart.md「人が画面で確かめる」の 4）。モック専用の exe だけを起動する（ADR-005）。
    /// 保存した目盛は、テストごとの一時フォルダに置く（利用者の設定を書き換えない）。
    /// </summary>
    [TestFixture]
    [Apartment(System.Threading.ApartmentState.STA)]
    public class UserStory4Tests
    {
        private static string Sample(string file)
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
            {
                dir = dir.Parent;
            }

            return Path.Combine(dir!.FullName, "docs", "03_reference", "tpcexcel", "source", "Tpc-Excel2024_V11", "sampl-data", file);
        }

        private static void OpenServo(AppSession session)
        {
            session.Click("StartPage.Open.ServoResponse");
            session.OpenCsv(Sample("servosmpl1.csv"));
            session.SetText("Analysis.Settings.ControlCycleMs", "4");
            session.Click("Analysis.Run");
            Assert.That(session.Find("Analysis.Chart.Main"), Is.Not.Null);
        }

        [Test]
        public void NumericScale_SaveAndLoadAfterRestart()
        {
            string settings;
            using (var session = AppSession.Launch())
            {
                settings = session.SettingsFolder;
                OpenServo(session);

                // 帯に数値で入れる（受け入れ条件 2）
                session.SetText("Scale.Time.Min", "0");
                session.SetText("Scale.Time.Max", "1000");
                Assert.That(session.GetText("Scale.Time.Max"), Is.EqualTo("1000"));

                // 名前を付けて保存する（受け入れ条件 4）
                session.SetText("Scale.SaveName", "最初の 1 秒");
                session.Click("Scale.Save");

                // 自動に戻す
                session.Click("Scale.Reset");
                Assert.That(AppSessionExtensions.WaitFor(() => session.GetText("Scale.Time.Max") == string.Empty ? new object() : null, 5), Is.Not.Null);
            }

            // 起動し直して、同じ種類の解析で呼び出す
            using (var session = AppSession.Launch(settings))
            {
                OpenServo(session);
                var list = (session.Find("Scale.SavedList") ?? throw new InvalidOperationException("保存した目盛の一覧がない")).AsComboBox();
                list.Expand();
                list.Select(0);
                list.Collapse();
                session.Click("Scale.Load");

                Assert.That(AppSessionExtensions.WaitFor(() => session.GetText("Scale.Time.Max") == "1000" ? new object() : null, 5), Is.Not.Null,
                    "起動し直しても同じ目盛にできる");
                Assert.That(File.Exists(Path.Combine(settings, "scales.json")), Is.True, "PC に持つ設定のファイルに保存した");
            }
        }

        [Test]
        public void MouseWheelOnChart_WritesRangeBackToScale()
        {
            using var session = AppSession.Launch();
            OpenServo(session);
            Assert.That(session.GetText("Scale.Time.Min"), Is.Empty, "初めは自動");

            var chart = session.Find("Analysis.Chart.Main")!;
            var r = chart.BoundingRectangle;
            Mouse.MoveTo(new System.Drawing.Point(r.Left + (r.Width / 2), r.Top + (r.Height / 2)));
            Mouse.Scroll(1);

            Assert.That(AppSessionExtensions.WaitFor(() => session.GetText("Scale.Time.Min").Length > 0 ? new object() : null, 5), Is.Not.Null,
                "ホイールで拡大した範囲が目盛に書き戻され、帯の数値に出る（受け入れ条件 1）");

            // ダブルクリックで自動に戻す
            Mouse.DoubleClick(MouseButton.Left);
            Assert.That(AppSessionExtensions.WaitFor(() => session.GetText("Scale.Time.Min").Length == 0 ? new object() : null, 5), Is.Not.Null,
                "ダブルクリックで自動の目盛に戻る");
        }
    }
}
