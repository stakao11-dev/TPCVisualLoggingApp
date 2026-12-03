using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TpcVisualLogging.Plotting;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.App.Plotting
{
    /// <summary>
    /// グラフの画面（T037、T093）。<see cref="Model"/> が変わったら、<see cref="ChartRenderer"/> で描き直す。
    /// マウスでの目盛の操作（FR-035、User Story 4 の受け入れ条件 1、3）:
    /// - ホイール: マウスの位置を中心に拡大・縮小し、変えた範囲を <see cref="ScaleTarget"/> に書き戻す（比べるときは共有の目盛なので両方に効く）。
    /// - ダブルクリック: このグラフの軸を自動の目盛に戻す。
    /// - Ctrl + ホイール: 偏差スケールのある解析（真円精度）では、偏差スケールを 1・2・5 の刻みで変える。
    /// 目盛とつながっていない軸（X-Y の軌跡の下見）は、書き戻さずにその場で拡大・縮小する。
    /// ScottPlot の標準のマウス操作は使わない（目盛と食い違わないように）。
    /// </summary>
    public partial class ChartView : UserControl
    {
        /// <summary>ホイールの 1 段で拡大するときの倍率（範囲の幅にかける）。</summary>
        private const double ZoomInFactor = 0.8;

        public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(
            nameof(Model), typeof(ChartModel), typeof(ChartView), new PropertyMetadata(null, OnModelChanged));

        public static readonly DependencyProperty ScaleTargetProperty = DependencyProperty.Register(
            nameof(ScaleTarget), typeof(ScaleState), typeof(ChartView), new PropertyMetadata(null));

        public ChartView()
        {
            InitializeComponent();
            Plot.UserInputProcessor.Disable();
            Plot.PreviewMouseWheel += OnMouseWheel;
            Plot.PreviewMouseDown += OnMouseDown;
        }

        public ChartModel? Model
        {
            get => (ChartModel?)GetValue(ModelProperty);
            set => SetValue(ModelProperty, value);
        }

        /// <summary>マウスで変えた範囲の書き戻し先（解析の目盛）。</summary>
        public ScaleState? ScaleTarget
        {
            get => (ScaleState?)GetValue(ScaleTargetProperty);
            set => SetValue(ScaleTargetProperty, value);
        }

        private static void OnModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var view = (ChartView)d;
            if (e.NewValue is ChartModel model)
            {
                // 注記はグラフの下（XAML）に出すので、グラフの中には描かない
                ChartRenderer.Apply(view.Plot.Plot, model, includeNotes: false);
            }
            else
            {
                view.Plot.Plot.Clear();
            }

            view.Plot.Refresh();
        }

        private void OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var model = Model;
            if (model == null)
            {
                return;
            }

            e.Handled = true;
            var scale = ScaleTarget;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                // 偏差スケール（真円精度だけが持つ）を 1・2・5 の刻みで変える
                if (scale?.DeviationScale is double current)
                {
                    scale.DeviationScale = ScaleState.StepDeviationScale(current, e.Delta > 0 ? -1 : 1);
                }

                return;
            }

            double factor = e.Delta > 0 ? ZoomInFactor : 1 / ZoomInFactor;
            var limits = Plot.Plot.Axes.GetLimits();
            var position = e.GetPosition(Plot);
            var center = Plot.Plot.GetCoordinates(
                new ScottPlot.Pixel((float)(position.X * Plot.DisplayScale), (float)(position.Y * Plot.DisplayScale)));

            var x = Zoom(limits.Left, limits.Right, center.X, factor);
            var y = Zoom(limits.Bottom, limits.Top, center.Y, factor);
            Write(model, scale, x, y);
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || e.ClickCount != 2 || Model is not { } model)
            {
                return;
            }

            e.Handled = true;
            var keys = new List<string>();
            if (model.XAxis.ScaleKey is { } xk)
            {
                keys.Add(xk);
            }

            if (model.YAxis.ScaleKey is { } yk)
            {
                keys.Add(yk);
            }

            if (ScaleTarget != null && keys.Count > 0)
            {
                ScaleTarget.ResetAxes(keys.ToArray());
            }
            else
            {
                // 目盛とつながっていないグラフは、その場で描き直して自動の範囲に戻す
                ChartRenderer.Apply(Plot.Plot, model, includeNotes: false);
                Plot.Refresh();
            }
        }

        private static AxisRange? Zoom(double min, double max, double center, double factor)
        {
            if (!(min < max) || double.IsNaN(center))
            {
                return null;
            }

            double a = center - ((center - min) * factor);
            double b = center + ((max - center) * factor);
            return a < b ? new AxisRange(a, b) : (AxisRange?)null;
        }

        /// <summary>範囲を目盛に書き戻す。目盛とつながっていない軸は、その場で描く範囲だけを変える。</summary>
        private void Write(ChartModel model, ScaleState? scale, AxisRange? x, AxisRange? y)
        {
            var ranges = new List<KeyValuePair<string, AxisRange?>>();
            bool local = false;
            if (x.HasValue)
            {
                if (scale != null && model.XAxis.ScaleKey is { } xk)
                {
                    ranges.Add(new KeyValuePair<string, AxisRange?>(xk, x));
                }
                else
                {
                    Plot.Plot.Axes.SetLimitsX(x.Value.Min, x.Value.Max);
                    local = true;
                }
            }

            if (y.HasValue)
            {
                if (scale != null && model.YAxis.ScaleKey is { } yk)
                {
                    ranges.Add(new KeyValuePair<string, AxisRange?>(yk, y));
                }
                else
                {
                    Plot.Plot.Axes.SetLimitsY(y.Value.Min, y.Value.Max);
                    local = true;
                }
            }

            if (ranges.Count > 0)
            {
                // 目盛が変わると、解析の ViewModel がグラフのモデルを作り直し、ここに新しい Model が来て描き直される
                scale!.SetRanges(ranges);
            }

            if (local)
            {
                Plot.Refresh();
            }
        }
    }
}
