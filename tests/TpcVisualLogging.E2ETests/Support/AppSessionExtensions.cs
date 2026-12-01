using System;
using System.Linq;
using System.Threading;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;

namespace TpcVisualLogging.E2ETests.Support
{
    /// <summary>E2E でよく使う操作（AutomationId で部品を探す。contracts/ui-automation.md）。</summary>
    public static class AppSessionExtensions
    {
        /// <summary>メニューを開いて項目を押す（例: "Menu.File" → "Menu.File.OpenCsv"）。</summary>
        public static void ClickMenu(this AppSession session, string menuId, string itemId)
        {
            var menu = session.Find(menuId) ?? throw new InvalidOperationException("メニューがない: " + menuId);
            menu.AsMenuItem().Expand();
            var item = WaitFor(() => menu.FindFirstDescendant(cf => cf.ByAutomationId(itemId))
                ?? session.MainWindow.Automation.GetDesktop().FindFirstDescendant(cf => cf.ByAutomationId(itemId)))
                ?? throw new InvalidOperationException("メニューの項目がない: " + itemId);

            // マウスでポップアップを押すと位置の都合で不安定なので、UI Automation の Invoke で押す。
            // 押した先でファイルを選ぶ画面などが開くと Invoke が戻らないことがあるので、別のスレッドで呼ぶ
            var invoke = System.Threading.Tasks.Task.Run(() => item.AsMenuItem().Invoke());
            invoke.Wait(TimeSpan.FromSeconds(2));
        }

        /// <summary>
        /// 解析のタブの中の「CSV を開く」（ADR-016）で、ファイルを選ぶ画面にパスを入れて開く。
        /// <paramref name="buttonId"/> を変えると、「比べるデータを開く」なども同じ手順で使える。
        /// </summary>
        public static void OpenCsv(this AppSession session, string path, string buttonId = "Analysis.OpenCsv")
        {
            var button = session.Find(buttonId) ?? throw new InvalidOperationException("ボタンがない: " + buttonId);

            // 押した先でファイルを選ぶ画面が開くと Invoke が戻らないことがあるので、別のスレッドで押す
            var invoke = System.Threading.Tasks.Task.Run(() => button.AsButton().Invoke());
            invoke.Wait(TimeSpan.FromSeconds(2));
            var dialog = WaitFor(() => FindFileDialog(session), 20)
                ?? throw new InvalidOperationException("ファイルを選ぶ画面が出なかった。");

            // Windows の標準のファイルを選ぶ画面: ファイル名の欄は 1148、「開く」ボタンは 1
            var nameBox = WaitFor(() => dialog.FindFirstDescendant(cf => cf.ByAutomationId("1148").And(cf.ByControlType(ControlType.Edit))))
                ?? throw new InvalidOperationException("ファイル名の欄がない。");
            nameBox.AsTextBox().Text = path;
            var openButton = dialog.FindFirstDescendant(cf => cf.ByAutomationId("1").And(cf.ByControlType(ControlType.Button)));
            if (openButton != null)
            {
                openButton.AsButton().Invoke();
            }
            else
            {
                nameBox.Focus();
                Keyboard.Press(VirtualKeyShort.ENTER);
                Keyboard.Release(VirtualKeyShort.ENTER);
            }

            WaitFor(() => FindFileDialog(session) == null ? new object() : null, 20);
        }

        /// <summary>
        /// Windows の標準のファイルを選ぶ画面（クラス名 #32770）を、主の窓の子とデスクトップの両方から探す。
        /// 同じプロセスの窓だけを見る。
        /// </summary>
        private static AutomationElement? FindFileDialog(AppSession session)
        {
            var inMain = session.MainWindow.FindFirstChild(cf => cf.ByClassName("#32770"));
            if (inMain != null)
            {
                return inMain;
            }

            return session.MainWindow.Automation.GetDesktop()
                .FindAllChildren(cf => cf.ByClassName("#32770"))
                .FirstOrDefault(w => w.Properties.ProcessId.ValueOrDefault == session.ProcessId);
        }

        /// <summary>
        /// ボタンを押して、自分のプロセスの画面（ダイアログ）が開くのを待つ。ShowDialog で開く画面は Invoke が戻らないので、別のスレッドで押す。
        /// </summary>
        public static AutomationElement OpenDialog(this AppSession session, string buttonId, string dialogId)
        {
            var button = session.Find(buttonId) ?? throw new InvalidOperationException("ボタンがない: " + buttonId);
            var invoke = System.Threading.Tasks.Task.Run(() => button.AsButton().Invoke());
            invoke.Wait(TimeSpan.FromSeconds(2));
            return WaitFor(() => FindWindow(session, dialogId), 10)
                ?? throw new InvalidOperationException("画面が出なかった: " + dialogId);
        }

        /// <summary>自分のプロセスの窓を AutomationId で探す（主の窓の子と、デスクトップの子の両方）。</summary>
        public static AutomationElement? FindWindow(this AppSession session, string automationId)
        {
            var inMain = session.MainWindow.FindFirstChild(cf => cf.ByAutomationId(automationId));
            if (inMain != null)
            {
                return inMain;
            }

            return session.MainWindow.Automation.GetDesktop()
                .FindAllChildren(cf => cf.ByAutomationId(automationId))
                .FirstOrDefault(w => w.Properties.ProcessId.ValueOrDefault == session.ProcessId);
        }

        /// <summary>入力欄に文字を入れる。</summary>
        public static void SetText(this AppSession session, string automationId, string text)
        {
            var box = session.Find(automationId) ?? throw new InvalidOperationException("入力欄がない: " + automationId);
            box.AsTextBox().Text = text;
        }

        /// <summary>入力欄の文字を読む。</summary>
        public static string GetText(this AppSession session, string automationId)
        {
            var box = session.Find(automationId) ?? throw new InvalidOperationException("入力欄がない: " + automationId);
            return box.AsTextBox().Text;
        }

        /// <summary>
        /// 選択の部品（ComboBox）で選んでいる項目の文字。WPF の ComboBox は、開くまで項目が UI Automation に出ないので、一度開いて閉じる。
        /// </summary>
        public static string? SelectedText(this AppSession session, string automationId)
        {
            var combo = (session.Find(automationId) ?? throw new InvalidOperationException("選択の部品がない: " + automationId)).AsComboBox();
            combo.Expand();
            try
            {
                return WaitFor(() => combo.SelectedItem, 3)?.Text;
            }
            finally
            {
                combo.Collapse();
            }
        }

        /// <summary>ボタンを押す。</summary>
        public static void Click(this AppSession session, string automationId)
        {
            var button = session.Find(automationId) ?? throw new InvalidOperationException("ボタンがない: " + automationId);
            button.AsButton().Invoke();
        }

        /// <summary>部品が画面から消えるまで待つ。消えたら true。</summary>
        public static bool WaitUntilGone(this AppSession session, string automationId, double timeoutSeconds = 10)
        {
            var until = DateTime.UtcNow.AddSeconds(timeoutSeconds);
            while (DateTime.UtcNow < until)
            {
                var el = session.MainWindow.FindFirstDescendant(cf => cf.ByAutomationId(automationId));
                if (el == null || el.IsOffscreen)
                {
                    return true;
                }

                Thread.Sleep(200);
            }

            return false;
        }

        public static T? WaitFor<T>(Func<T?> get, double timeoutSeconds = 10)
            where T : class
        {
            var until = DateTime.UtcNow.AddSeconds(timeoutSeconds);
            while (true)
            {
                T? value = null;
                try
                {
                    value = get();
                }
                catch (Exception)
                {
                    // 画面が作られる途中で探すと失敗することがある。もう一度探す
                }

                if (value != null || DateTime.UtcNow > until)
                {
                    return value;
                }

                Thread.Sleep(200);
            }
        }
    }
}
