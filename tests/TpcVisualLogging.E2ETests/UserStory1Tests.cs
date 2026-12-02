using System;
using System.IO;
using NUnit.Framework;
using TpcVisualLogging.E2ETests.Support;

namespace TpcVisualLogging.E2ETests
{
    /// <summary>
    /// User Story 1 の主な流れ（T051、T144。受け入れ条件 1、2、6、7、10。ADR-016、ADR-017）。モック専用の exe だけを起動する（ADR-005）。
    /// 起動 → 最初の画面で解析を選ぶ → タブで CSV を開く → X-Y の軌跡 → 「解析」→ 入力欄を変えると印が出て、「解析」で消える。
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
        public void ChooseLinearity_OpenCsv_RunAndEdit()
        {
            using var session = AppSession.Launch();

            Assert.That(session.Find("StartPage.Open.Linearity"), Is.Not.Null, "起動した直後に 3 つの解析のボタンが出る（受け入れ条件 10）");
            Assert.That(session.Find("StartPage.Open.ServoResponse"), Is.Not.Null);
            Assert.That(session.Find("StartPage.Open.Circularity"), Is.Not.Null);

            session.Click("StartPage.Open.Linearity");
            session.OpenCsv(Sample("linsmpl1.csv"));

            var fileName = session.Find("Analysis.DataFileName");
            Assert.That(fileName, Is.Not.Null);
            Assert.That(fileName!.Name, Is.EqualTo("linsmpl1.csv"), "タブに読み込んだファイル名が出る");
            Assert.That(session.Find("Analysis.Preview"), Is.Not.Null, "直線精度では、最初に「解析」を押すまで X-Y の軌跡を出す（FR-010）");
            Assert.That(session.Find("Analysis.InitialGuessNote"), Is.Not.Null, "初期値が目安であることが分かる（FR-029）");
            Assert.That(session.GetText("Analysis.Settings.StartX"), Is.EqualTo("1"), "読み込んだら初期値が入力欄に出る（FR-029。MVP の確認 #9）");
            Assert.That(session.GetText("Analysis.Settings.EndY"), Is.EqualTo("400000"));
            Assert.That(session.GetText("Analysis.Settings.RangeEnd"), Is.EqualTo("1743"));

            session.Click("Analysis.Run");
            Assert.That(session.Find("Analysis.Chart.Locus"), Is.Not.Null);
            Assert.That(session.Find("Analysis.Chart.L"), Is.Not.Null);
            Assert.That(session.Find("Analysis.Splitter.Locus"), Is.Not.Null, "軌跡と L・Ex・Ey の境界を動かせる（MVP の確認 #22）");
            Assert.That(session.Find("Analysis.Splitter.L"), Is.Not.Null);
            Assert.That(session.WaitUntilGone("Analysis.Preview", 5), Is.True, "「解析」のあとは X-Y の軌跡ではなくグラフ");
            Assert.That(session.WaitUntilGone("Analysis.SettingsChangedIndicator", 3), Is.True);

            session.SetText("Analysis.Settings.EndX", "300000");
            Assert.That(session.Find("Analysis.SettingsChangedIndicator", 5), Is.Not.Null, "入力欄を変えると印が出る（受け入れ条件 6）");

            session.Click("Analysis.Run");
            Assert.That(session.WaitUntilGone("Analysis.SettingsChangedIndicator"), Is.True, "「解析」で印が消える（受け入れ条件 7）");
        }

        [Test]
        public void ServoResponse_HasNoLocusAndHasUnitSelector()
        {
            using var session = AppSession.Launch();

            session.Click("StartPage.Open.ServoResponse");
            session.OpenCsv(Sample("servosmpl1.csv"));

            Assert.That(session.Find("Analysis.DataFileName"), Is.Not.Null);
            Assert.That(session.Find("Analysis.Preview", 2), Is.Null, "サーボ応答精度では X-Y の軌跡を出さない（MVP の確認 #4）");
            Assert.That(session.Find("Analysis.Settings.ControlCycleUnit"), Is.Not.Null, "制御周期の単位を選べる（ADR-017）");

            session.SetText("Analysis.Settings.ControlCycleMs", "4");
            session.Click("Analysis.Run");
            Assert.That(session.Find("Analysis.Chart.Main"), Is.Not.Null);
        }
    }
}
