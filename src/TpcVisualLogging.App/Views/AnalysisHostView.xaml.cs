using System.Windows.Controls;
using System.Windows.Input;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.App.Views
{
    /// <summary>解析のタブの中身（1 つのデータ・並べる・重ねる。T085、T152）。</summary>
    public partial class AnalysisHostView : UserControl
    {
        public AnalysisHostView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// ずらし量の入力欄の上でホイールを回すと、1 刻みずつ変える（Shift を押しながらなら 10 刻み。MVP の確認 #18）。
        /// </summary>
        private void OnOffsetMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (DataContext is not AnalysisTabViewModel { Comparison: { } comparison } || sender is not TextBox box)
            {
                return;
            }

            int steps = (e.Delta > 0 ? 1 : -1) * ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1);
            if (Equals(box.Tag, "Right"))
            {
                comparison.StepSecondaryOffset(steps);
            }
            else
            {
                comparison.StepPrimaryOffset(steps);
            }

            e.Handled = true;
        }
    }
}
