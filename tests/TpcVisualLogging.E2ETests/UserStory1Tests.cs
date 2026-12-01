using System;
using System.IO;
using NUnit.Framework;
using TpcVisualLogging.E2ETests.Support;

namespace TpcVisualLogging.E2ETests
{
    /// <summary>
    /// User Story 1 の主な流れ（T051。受け入れ条件 1、6、7）。モック専用の exe だけを起動する（ADR-005）。
    /// CSV を開く → 直線精度を開く → 「解析」→ 入力欄を変えると印が出て、「解析」で消える。
    /// </summary>
    [TestFixture]
    [Apartment(System.Threading.ApartmentState.STA)]
    public class UserStory1Tests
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

        [Test]
        public void OpenCsv_OpenLinearity_RunAndEdit()
        {
            using var session = AppSession.Launch();

            session.OpenCsv(Sample("linsmpl1.csv"));
            var list = session.Find("DatasetList");
            Assert.That(list, Is.Not.Null);
            Assert.That(AppSessionExtensions.WaitFor(() => list!.FindFirstDescendant(cf => cf.ByName("linsmpl1.csv"))),
                Is.Not.Null, "データの一覧にファイル名が出る");
            Assert.That(session.Find("Preview.Chart"), Is.Not.Null, "X-Y の軌跡が出る（FR-010）");

            session.ClickMenu("Menu.Analysis", "Analysis.Open.Linearity");
            Assert.That(session.Find("Analysis.InitialGuessNote"), Is.Not.Null, "初期値が目安であることが分かる（FR-029）");

            session.Click("Analysis.Run");
            Assert.That(session.Find("Analysis.Chart.Locus"), Is.Not.Null);
            Assert.That(session.Find("Analysis.Chart.L"), Is.Not.Null);
            Assert.That(session.WaitUntilGone("Analysis.SettingsChangedIndicator", 3), Is.True);

            session.SetText("Analysis.Settings.EndX", "300000");
            Assert.That(session.Find("Analysis.SettingsChangedIndicator", 5), Is.Not.Null, "入力欄を変えると印が出る（受け入れ条件 6）");

            session.Click("Analysis.Run");
            Assert.That(session.WaitUntilGone("Analysis.SettingsChangedIndicator"), Is.True, "「解析」で印が消える（受け入れ条件 7）");
        }
    }
}
