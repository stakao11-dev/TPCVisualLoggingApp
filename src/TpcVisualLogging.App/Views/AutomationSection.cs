using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace TpcVisualLogging.App.Views
{
    /// <summary>
    /// UI Automation に出る入れ物（比べるときの左右の部品を、E2E が AutomationId で見分けるため。contracts/ui-automation.md）。
    /// ContentControl や Panel は UI Automation の木に出ないので、自分の Peer を作る。
    /// </summary>
    public sealed class AutomationSection : ContentControl
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
    }
}
