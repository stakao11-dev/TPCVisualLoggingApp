using System.Windows;
using System.Windows.Controls.Primitives;
using TpcVisualLogging.App.Views;

namespace TpcVisualLogging.App.Plotting
{
    /// <summary>
    /// グラフの隅の「最大化／元に戻す」（FR-031a、ADR-020）。
    /// 押したら（マウスでも UI Automation の切り替えでも）、自分では状態を変えず、そのグラフを大きくするか元に戻すよう頼む。
    /// 切り替えの状態（IsChecked）は、そのグラフを大きくしているか（<see cref="ChartMaximize.IsMaximizedProperty"/>）に結び付けて出す。
    /// </summary>
    public sealed class ChartMaximizeButton : ToggleButton
    {
        protected override void OnToggle()
        {
            for (DependencyObject? d = this; d != null; d = System.Windows.Media.VisualTreeHelper.GetParent(d))
            {
                if (d is ChartView chart)
                {
                    ChartMaximize.Toggle(chart);
                    return;
                }
            }
        }
    }
}
