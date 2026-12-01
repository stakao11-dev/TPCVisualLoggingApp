using System;
using System.IO;
using FlaUI.Core.AutomationElements;
using NUnit.Framework;
using TpcVisualLogging.E2ETests.Support;

namespace TpcVisualLogging.E2ETests
{
    /// <summary>
    /// User Story 3 の主な流れ（T081。受け入れ条件 1、6、7。SC-006。quickstart.md「人が画面で確かめる」の 3）。モック専用の exe だけを起動する（ADR-005）。
    /// 真円精度を選ぶ → CSV を開く → 比べるデータを開く → 並べる（4 回の操作）。半径を違えると重ねられない理由が出る。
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

        private static AutomationElement In(AppSession session, string sectionId, string automationId)
        {
            var section = session.Find(sectionId) ?? throw new InvalidOperationException("部品がない: " + sectionId);
            return AppSessionExtensions.WaitFor(() => section.FindFirstDescendant(cf => cf.ByAutomationId(automationId)))
                ?? throw new InvalidOperationException("部品がない: " + sectionId + " / " + automationId);
        }

        private static void Analyze(AppSession session, string side, string radius, string centerX, string centerY)
        {
            In(session, side, "Analysis.Settings.Radius").AsTextBox().Text = radius;
            In(session, side, "Analysis.Settings.CenterX").AsTextBox().Text = centerX;
            In(session, side, "Analysis.Settings.CenterY").AsTextBox().Text = centerY;
            In(session, side, "Analysis.Run").AsButton().Invoke();
        }

        [Test]
        public void Circularity_CompareSideBySide_InFourOperations_ThenOverlayNeedsSameRadius()
        {
            using var session = AppSession.Launch();

            // 1. 解析を選ぶ 2. CSV を開く 3. 比べるデータを開く 4. 並べる（SC-006）
            session.Click("StartPage.Open.Circularity");
            session.OpenCsv(Sample("cirsmpl1.csv"));
            session.OpenCsv(Sample("cirsmpl2.csv"), "Compare.OpenCsv");
            var sideBySide = session.Find("Compare.Mode.SideBySide") ?? throw new InvalidOperationException("並べるがない");
            sideBySide.Patterns.SelectionItem.Pattern.Select();

            Assert.That(session.Find("Compare.Left"), Is.Not.Null, "左右に 2 つ並ぶ（受け入れ条件 1）");
            Assert.That(session.Find("Compare.Right"), Is.Not.Null);
            Assert.That(session.Find("Compare.Header.Left")!.Name, Does.Contain("cirsmpl1.csv"), "見出しにファイル名（FR-034）");
            Assert.That(session.Find("Compare.Header.Right")!.Name, Does.Contain("cirsmpl2.csv"));

            // 解析の設定は左右別。半径を違える
            Analyze(session, "Compare.Primary", "50000", "-210000", "400000");
            Analyze(session, "Compare.Secondary", "40000", "750000", "800000");
            Assert.That(In(session, "Compare.Left", "Analysis.Chart.Main"), Is.Not.Null);
            Assert.That(In(session, "Compare.Right", "Analysis.Chart.Main"), Is.Not.Null);

            var overlay = session.Find("Compare.Mode.Overlay")!;
            Assert.That(AppSessionExtensions.WaitFor(() => overlay.IsEnabled ? null : new object(), 5), Is.Not.Null,
                "半径が違うと「重ねる」は選べない（受け入れ条件 6）");
            var reason = session.Find("Compare.OverlayUnavailableReason");
            Assert.That(reason, Is.Not.Null);
            Assert.That(reason!.Name, Does.Contain("50000").And.Contain("40000"), "理由と 2 つの半径");

            // 半径をそろえると重ねられる
            Analyze(session, "Compare.Secondary", "50000", "750000", "800000");
            Assert.That(AppSessionExtensions.WaitFor(() => overlay.IsEnabled ? new object() : null, 5), Is.Not.Null);
            overlay.Patterns.SelectionItem.Pattern.Select();
            Assert.That(In(session, "Compare.Overlay", "Analysis.Chart.Main"), Is.Not.Null, "1 つのグラフに重ねる");

            // 比べるのをやめると元の画面に戻る（受け入れ条件 7）
            session.Click("Compare.Stop");
            Assert.That(session.WaitUntilGone("Compare.Right", 5), Is.True);
            Assert.That(session.Find("Analysis.Chart.Main"), Is.Not.Null);
        }
    }
}
