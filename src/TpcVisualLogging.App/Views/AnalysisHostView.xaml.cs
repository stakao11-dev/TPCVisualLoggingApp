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
        /// ずらし量の入力欄の上でホイールを回すと、1 段で 10 刻み変える（Shift を押しながらなら 1 刻み。FR-034a、ADR-019）。
        /// </summary>
        private void OnOffsetMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (DataContext is not AnalysisTabViewModel { Comparison: { } comparison } || sender is not TextBox box)
            {
                return;
            }

            int notches = e.Delta > 0 ? 1 : -1;
            bool fine = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            if (Equals(box.Tag, "Right"))
            {
                comparison.WheelSecondaryOffset(notches, fine);
            }
            else
            {
                comparison.WheelPrimaryOffset(notches, fine);
            }

            e.Handled = true;
        }
    }
}
