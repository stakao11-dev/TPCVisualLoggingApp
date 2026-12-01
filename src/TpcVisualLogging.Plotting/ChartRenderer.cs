using System;
using System.Linq;
using ScottPlot;
using TpcVisualLogging.ViewModels.Charts;

namespace TpcVisualLogging.Plotting
{
    /// <summary>
    /// グラフのモデルを ScottPlot の Plot に描く（research R2、R14）。グラフの部品への依存は、この部品の中に閉じ込める。
    /// 画面（WpfPlot）でも、画面を出さない PNG（画像の比較。ADR-013）でも同じ描き方にする。
    /// </summary>
    public static class ChartRenderer
    {
        private static readonly IPalette Palette = new ScottPlot.Palettes.Category10();

        /// <summary>新しい Plot に描く。</summary>
        public static Plot Render(ChartModel model)
        {
            var plot = new Plot();
            Apply(plot, model);
            return plot;
        }

        /// <summary>既存の Plot（WpfPlot の Plot など）を消して描き直す。</summary>
        public static void Apply(Plot plot, ChartModel model)
        {
            if (plot == null)
            {
                throw new ArgumentNullException(nameof(plot));
            }

            if (model == null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            plot.Clear();

            foreach (var s in model.Series.Where(s => s.Visible))
            {
                AddSeries(plot, s);
            }

            plot.Title(model.Title);
            plot.XLabel(model.XAxis.Label);
            plot.YLabel(model.YAxis.Label);
            plot.Axes.Bottom.TickLabelStyle.IsVisible = model.XAxis.ShowTickLabels;
            plot.Axes.Left.TickLabelStyle.IsVisible = model.YAxis.ShowTickLabels;

            plot.Axes.AutoScale();
            if (model.XAxis.Range is { } xr)
            {
                plot.Axes.SetLimitsX(xr.Min, xr.Max);
            }

            if (model.YAxis.Range is { } yr)
            {
                plot.Axes.SetLimitsY(yr.Min, yr.Max);
            }

            if (model.EqualAspect)
            {
                plot.Axes.SquareUnits();
            }

            // 計算に使った設定（FR-016a）と今の目盛（FR-038）は、プリントスクリーンで写る位置（グラフの隅）に書く
            if (!string.IsNullOrEmpty(model.AppliedSettingsText))
            {
                plot.Add.Annotation(model.AppliedSettingsText, Alignment.UpperLeft);
            }

            if (!string.IsNullOrEmpty(model.ScaleText))
            {
                plot.Add.Annotation(model.ScaleText, Alignment.UpperRight);
            }

            if (model.Notes.Count > 0)
            {
                plot.Add.Annotation(string.Join("\n", model.Notes), Alignment.LowerLeft);
            }

            if (model.Series.Any(s => s.Visible && !string.IsNullOrEmpty(s.Name)))
            {
                plot.ShowLegend(Alignment.LowerRight);
            }
            else
            {
                plot.HideLegend();
            }

            // 日本語の文字を描けるフォントを選ぶ
            plot.Font.Automatic();
        }

        /// <summary>画面を出さずに PNG にする（画像の比較のテスト、速さのテスト）。</summary>
        public static byte[] RenderToPng(ChartModel model, int width, int height)
        {
            var plot = Render(model);
            return plot.GetImageBytes(width, height, ImageFormat.Png);
        }

        private static void AddSeries(Plot plot, ChartSeries s)
        {
            var color = Palette.GetColor(s.ColorIndex);
            if (s.IsEvenlySpaced && s.Style == SeriesStyle.Line)
            {
                // 等間隔の系列は Signal（間引きを部品が行い、大量の点でも速い）
                var sig = plot.Add.Signal(s.Y, s.EvenStepX!.Value);
                sig.Data.XOffset = s.EvenStartX!.Value;
                sig.Color = color;
                sig.LegendText = s.Name;
                return;
            }

            var sc = plot.Add.Scatter(s.X, s.Y);
            sc.Color = color;
            sc.LegendText = s.Name;
            switch (s.Style)
            {
                case SeriesStyle.Line:
                    sc.LineWidth = 1;
                    sc.MarkerSize = 0;
                    break;
                case SeriesStyle.Points:
                    sc.LineWidth = 0;
                    sc.MarkerSize = s.MarkerSize;
                    sc.MarkerShape = MarkerShape.FilledSquare;
                    break;
                case SeriesStyle.DashedLine:
                    sc.LineWidth = 1;
                    sc.MarkerSize = 0;
                    sc.LinePattern = LinePattern.Dashed;
                    break;
                case SeriesStyle.OpenCircle:
                    sc.LineWidth = 0;
                    sc.MarkerSize = s.MarkerSize;
                    sc.MarkerShape = MarkerShape.OpenCircle;
                    break;
            }
        }
    }
}
