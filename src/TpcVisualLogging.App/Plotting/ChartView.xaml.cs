using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using TpcVisualLogging.Plotting;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.App.Plotting
{
    /// <summary>
    /// グラフの画面（T037、T093、T160）。<see cref="Model"/> が変わったら、<see cref="ChartRenderer"/> で描き直す。
    /// マウスでの目盛の操作（FR-035、ADR-019）:
    /// - ホイール: マウスの位置を中心に拡大・縮小する。グラフの中なら縦横の両方、軸の目盛の数字の上ならその軸だけ
    ///   （真円精度は縦横同じ縮尺なので、いつも両方）。
    /// - 左ドラッグ: 移動する。動かしている間はこのグラフだけを描き直し、離したときに目盛に書き戻す。
    /// - ダブルクリック: このグラフの軸を初めの表示範囲に戻す。
    /// - Ctrl + ホイール: 偏差スケールのある解析（真円精度）では、偏差スケールを 1・2・5 の刻みで変える。
    /// 変えた範囲は軸の名前ごとに <see cref="ScaleTarget"/> に書き戻す（比べるときは共有の目盛なので両方に効く）。
    /// 目盛とつながっていない軸（X-Y の軌跡の下見）は、書き戻さずにその場で変える。
    /// ScottPlot の標準のマウス操作は使わない（目盛と食い違わないように）。
    /// 今の目盛（グラフの隅に出す値。FR-038）は、UI Automation の HelpText にも出す（E2E のテストで読む）。
    /// </summary>
    public partial class ChartView : UserControl
    {
        /// <summary>ホイールの 1 段で拡大するときの倍率（範囲の幅にかける）。</summary>
        private const double ZoomInFactor = 0.8;

        /// <summary>左ボタンを押してからこれより動かしたら、ドラッグ（移動）とみなす（クリックやダブルクリックと分ける）。</summary>
        private const double DragThreshold = 4;

        public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(
            nameof(Model), typeof(ChartModel), typeof(ChartView), new PropertyMetadata(null, OnModelChanged));

        public static readonly DependencyProperty ScaleTargetProperty = DependencyProperty.Register(
            nameof(ScaleTarget), typeof(ScaleState), typeof(ChartView), new PropertyMetadata(null));

        private Drag? _drag;

        public ChartView()
        {
            InitializeComponent();
            Plot.UserInputProcessor.Disable();
            Plot.PreviewMouseWheel += OnMouseWheel;
            Plot.PreviewMouseDown += OnMouseDown;
            Plot.PreviewMouseMove += OnMouseMove;
            Plot.PreviewMouseUp += OnMouseUp;
            Plot.LostMouseCapture += (_, __) => EndDrag(commit: true);

            // 「最大化」のボタンの AutomationId は、グラフの AutomationId（Analysis.Chart.<名前>）に .Maximize を付ける（ADR-020）
            Loaded += (_, __) => AutomationProperties.SetAutomationId(MaximizeButton, AutomationProperties.GetAutomationId(this) + ".Maximize");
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

            AutomationProperties.SetHelpText(view, (e.NewValue as ChartModel)?.ScaleText ?? string.Empty);
            view.Plot.Refresh();
        }

        /// <summary>WPF の位置（DIP）を ScottPlot のピクセルにする。</summary>
        private ScottPlot.Pixel ToPixel(Point position) =>
            new ScottPlot.Pixel((float)(position.X * Plot.DisplayScale), (float)(position.Y * Plot.DisplayScale));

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
            var pixel = ToPixel(e.GetPosition(Plot));
            var center = Plot.Plot.GetCoordinates(pixel);

            // 軸の目盛の数字の上なら、その軸だけ（縦横同じ縮尺のグラフは、いつも両方）
            bool xOnly = false;
            bool yOnly = false;
            if (!model.EqualAspect)
            {
                var axis = Plot.Plot.GetAxis(pixel);
                xOnly = axis is ScottPlot.IXAxis;
                yOnly = axis is ScottPlot.IYAxis;
            }

            var x = yOnly ? null : Zoom(limits.Left, limits.Right, center.X, factor);
            var y = xOnly ? null : Zoom(limits.Bottom, limits.Top, center.Y, factor);
            Write(model, scale, x, y);
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || Model is not { } model)
            {
                return;
            }

            if (e.ClickCount == 2)
            {
                e.Handled = true;
                EndDrag(commit: false);
                ResetToInitial(model);
                return;
            }

            // ダブルクリックのすぐあとに押すと ClickCount が 3 以上になる。そのときもドラッグの始まりとして扱う
            {
                var limits = Plot.Plot.Axes.GetLimits();
                var dataRect = Plot.Plot.RenderManager.LastRender.DataRect;
                if (dataRect.Width > 0 && dataRect.Height > 0)
                {
                    _drag = new Drag(e.GetPosition(Plot), limits.Left, limits.Right, limits.Bottom, limits.Top, dataRect.Width, dataRect.Height);
                    Plot.CaptureMouse();
                }
            }
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (_drag is not { } drag)
            {
                return;
            }

            var position = e.GetPosition(Plot);
            double dx = position.X - drag.Start.X;
            double dy = position.Y - drag.Start.Y;
            if (!drag.Moved && (dx * dx) + (dy * dy) < DragThreshold * DragThreshold)
            {
                return;
            }

            drag.Moved = true;

            // マウスに合わせて中身を動かす（右へ動かすと見る範囲は左へ、下へ動かすと見る範囲は上へ）
            double shiftX = -dx * Plot.DisplayScale * (drag.Right - drag.Left) / drag.PixelWidth;
            double shiftY = dy * Plot.DisplayScale * (drag.Top - drag.Bottom) / drag.PixelHeight;
            Plot.Plot.Axes.SetLimits(drag.Left + shiftX, drag.Right + shiftX, drag.Bottom + shiftY, drag.Top + shiftY);
            Plot.Refresh();
            e.Handled = true;
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && _drag != null)
            {
                e.Handled = _drag.Moved;
                EndDrag(commit: true);
            }
        }

        /// <summary>ドラッグを終える。動かしていて <paramref name="commit"/> なら、動かした範囲を目盛に書き戻す。</summary>
        private void EndDrag(bool commit)
        {
            if (_drag is not { } drag)
            {
                return;
            }

            _drag = null;
            if (Plot.IsMouseCaptured)
            {
                Plot.ReleaseMouseCapture();
            }

            if (commit && drag.Moved && Model is { } model)
            {
                var limits = Plot.Plot.Axes.GetLimits();
                Write(model, ScaleTarget, Range(limits.Left, limits.Right), Range(limits.Bottom, limits.Top));
            }
        }

        /// <summary>このグラフの軸を初めの表示範囲に戻す（ダブルクリック）。</summary>
        private void ResetToInitial(ChartModel model)
        {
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
                // 目盛とつながっていないグラフは、その場で描き直して初めの範囲に戻す
                ChartRenderer.Apply(Plot.Plot, model, includeNotes: false);
                Plot.Refresh();
            }
        }

        private static AxisRange? Range(double min, double max) => min < max ? new AxisRange(min, max) : (AxisRange?)null;

        private static AxisRange? Zoom(double min, double max, double center, double factor)
        {
            if (!(min < max) || double.IsNaN(center))
            {
                return null;
            }

            double a = center - ((center - min) * factor);
            double b = center + ((max - center) * factor);
            return Range(a, b);
        }

        /// <summary>範囲を目盛に書き戻す（null の軸は変えない）。目盛とつながっていない軸は、その場で描く範囲だけを変える。</summary>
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

        /// <summary>左ドラッグの途中の状態（押した位置と、そのときの範囲と描く場所の大きさ）。</summary>
        private sealed class Drag
        {
            public Drag(Point start, double left, double right, double bottom, double top, double pixelWidth, double pixelHeight)
            {
                Start = start;
                Left = left;
                Right = right;
                Bottom = bottom;
                Top = top;
                PixelWidth = pixelWidth;
                PixelHeight = pixelHeight;
            }

            public Point Start { get; }

            public double Left { get; }

            public double Right { get; }

            public double Bottom { get; }

            public double Top { get; }

            public double PixelWidth { get; }

            public double PixelHeight { get; }

            public bool Moved { get; set; }
        }
    }
}
