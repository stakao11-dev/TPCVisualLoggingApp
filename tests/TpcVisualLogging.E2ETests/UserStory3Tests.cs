using System;
using System.IO;
using System.Linq;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using NUnit.Framework;
using TpcVisualLogging.E2ETests.Support;

namespace TpcVisualLogging.E2ETests
{
    /// <summary>
    /// User Story 3 の主な流れ（T081、T148。受け入れ条件 1、3、6、7、8、10。SC-006。ADR-018。quickstart.md「人が画面で確かめる」の 3）。
    /// モック専用の exe だけを起動する（ADR-005）。
    /// 同じ解析のタブを 2 つ開いて読み込み → 一方のタブで相手を選ぶ（1 回の操作）→ 比べる。相手のタブを閉じると比べるのをやめる。
    /// </summary>
    [TestFixture]
    [Apartment(System.Threading.ApartmentState.STA)]
    public class UserStory3Tests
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

        private static AutomationElement[] TabItems(AppSession session) =>
            (session.Find("AnalysisTabs") ?? throw new InvalidOperationException("タブがない"))
                .FindAllChildren(cf => cf.ByControlType(ControlType.TabItem));

        /// <summary>タブの見出しの文字（見出しはテンプレートの中の文字の部品なので、そこから読む）。</summary>
        private static string TabHeader(AppSession session, int index) =>
            string.Join(" ", TabItems(session)[index].FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Select(t => t.Name));

        private static void SelectTab(AppSession session, int index)
        {
            TabItems(session)[index].Patterns.SelectionItem.Pattern.Select();
            System.Threading.Thread.Sleep(300);
        }

        /// <summary>解析を選んでタブを作り、CSV を読み込む（1 つ目は最初の画面、2 つ目からは「解析」メニュー）。</summary>
        private static void OpenTab(AppSession session, string moduleId, string file, bool first)
        {
            if (first)
            {
                session.Click("StartPage.Open." + moduleId);
            }
            else
            {
                session.ClickMenu("Menu.Analysis", "Analysis.Open." + moduleId);
            }

            session.OpenCsv(Sample(file));
        }

        private static void AnalyzeCircle(AppSession session, string radius, string centerX, string centerY)
        {
            session.SetText("Analysis.Settings.Radius", radius);
            session.SetText("Analysis.Settings.CenterX", centerX);
            session.SetText("Analysis.Settings.CenterY", centerY);
            session.Click("Analysis.Run");
        }

        private static void Select(AppSession session, string automationId) =>
            (session.Find(automationId) ?? throw new InvalidOperationException("部品がない: " + automationId))
                .Patterns.SelectionItem.Pattern.Select();

        [Test]
        public void Circularity_CompareWithOtherTab_ThenStopWhenPartnerIsClosed()
        {
            using var session = AppSession.Launch();

            OpenTab(session, "Circularity", "cirsmpl1.csv", first: true);
            AnalyzeCircle(session, "50000", "-210000", "400000");
            Assert.That(session.Find("Compare.NoPartner"), Is.Not.Null, "同じ解析のほかのタブがないと、開くよう知らせる");

            OpenTab(session, "Circularity", "cirsmpl2.csv", first: false);
            AnalyzeCircle(session, "40000", "750000", "800000");

            // 1 つ目のタブで、相手のタブを選ぶ（1 回の操作。SC-006）
            SelectTab(session, 0);
            var partner = (session.Find("Compare.Partner") ?? throw new InvalidOperationException("相手の選択がない")).AsComboBox();
            partner.Expand();
            partner.Select(0);
            partner.Collapse();

            Assert.That(AppSessionExtensions.WaitFor(() => TabHeader(session, 0).Contains("⇔") ? new object() : null, 5), Is.Not.Null,
                "見出しに相手のファイル名が添えられる（受け入れ条件 1）");
            Assert.That(session.Find("Compare.Left"), Is.Not.Null, "半径が違うので並べるで始まる");
            Assert.That(session.Find("Compare.Header.Right")!.Name, Does.Contain("cirsmpl2.csv"));
            var overlay = session.Find("Compare.Mode.Overlay")!;
            Assert.That(overlay.IsEnabled, Is.False, "半径が違うと重ねられない（受け入れ条件 6）");
            Assert.That(session.Find("Compare.OverlayUnavailableReason")!.Name, Does.Contain("50000").And.Contain("40000"));

            // 帯の「右」で相手の解析の設定を出し、半径をそろえる（受け入れ条件 3）
            Select(session, "Compare.Side.Right");
            Assert.That(AppSessionExtensions.WaitFor(() => session.GetText("Analysis.Settings.Radius") == "40000" ? new object() : null, 5), Is.Not.Null,
                "右は相手のタブの解析の設定");
            AnalyzeCircle(session, "50000", "750000", "800000");
            Assert.That(AppSessionExtensions.WaitFor(() => overlay.IsEnabled ? new object() : null, 5), Is.Not.Null);
            Select(session, "Compare.Mode.Overlay");
            Assert.That(session.Find("Compare.Overlay"), Is.Not.Null, "1 つのグラフに重ねる");

            // 相手のタブを閉じると、比べるのをやめて知らせる（受け入れ条件 10）
            var close = TabItems(session)[1].FindFirstDescendant(cf => cf.ByControlType(ControlType.Button));
            close!.AsButton().Invoke();
            Assert.That(session.Find("Compare.StoppedNotice", 5), Is.Not.Null);
            Assert.That(session.WaitUntilGone("Compare.Right", 5), Is.True);
            Assert.That(TabItems(session), Has.Length.EqualTo(1));
        }

        [Test]
        public void ServoResponse_OverlayAndShiftPartner()
        {
            using var session = AppSession.Launch();

            OpenTab(session, "ServoResponse", "servosmpl1.csv", first: true);
            session.SetText("Analysis.Settings.ControlCycleMs", "4");
            session.Click("Analysis.Run");
            OpenTab(session, "ServoResponse", "servosmpl2.csv", first: false);
            session.SetText("Analysis.Settings.ControlCycleMs", "4");
            session.Click("Analysis.Run");

            SelectTab(session, 1);
            var partner = session.Find("Compare.Partner")!.AsComboBox();
            partner.Expand();
            partner.Select(0);
            partner.Collapse();

            Assert.That(session.Find("Compare.Overlay"), Is.Not.Null, "重ねられるので重ねるで始まる（FR-032）");
            Assert.That(session.Find("Analysis.Chart.Main"), Is.Not.Null);

            // 横軸のずらし量（受け入れ条件 8）
            session.SetText("Compare.Offset.Right", "-100");
            Assert.That(session.GetText("Compare.Offset.Right"), Is.EqualTo("-100"));

            // ▲ で 1 刻み（制御周期 4 ms）ずつ変わり、数値の入力欄にも出る（MVP の確認 #18）
            session.Click("Compare.Offset.Right.Up");
            Assert.That(AppSessionExtensions.WaitFor(() => session.GetText("Compare.Offset.Right") == "-96" ? new object() : null, 5), Is.Not.Null);

            session.Click("Compare.Stop");
            Assert.That(session.WaitUntilGone("Compare.Overlay", 5), Is.True, "比べるのをやめると元の画面に戻る（受け入れ条件 7）");
        }
    }
}
