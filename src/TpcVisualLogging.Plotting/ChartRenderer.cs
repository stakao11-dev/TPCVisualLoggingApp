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

        /// <summary>
        /// 既存の Plot（WpfPlot の Plot など）を消して描き直す。
        /// <paramref name="includeNotes"/> が false なら、注記（量子化誤差など）をグラフの中に描かない
        /// （画面では、グラフの下に WPF で出す。research R19）。
        /// </summary>
        public static void Apply(Plot plot, ChartModel model, bool includeNotes = true)
        {
            if (plot == null)
            {
                throw new ArgumentNullException(nameof(plot));
            }

            if (model == null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            // 系列と注記に加えて、縦横の決まり（AxisRule）も消す。消さないと、描き直すたびに重なる
            plot.Clear();
            plot.Axes.Rules.Clear();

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
                // 縦横を同じ縮尺にする。どちらの向きも縮めずに、足りない向きを広げる（決めた範囲が必ず全部見える。FR-026）。
                // SquareUnits は横の範囲を保って縦を縮めるので、横長の場所では円の上下が切れた
                plot.Axes.Rules.Add(new ScottPlot.AxisRules.SquareZoomOut(plot.Axes.Bottom, plot.Axes.Left));
            }

            // 計算に使った設定（FR-016a）と今の目盛（FR-038）は、プリントスクリーンで写る位置（グラフの隅）に書く
            if (!string.IsNullOrEmpty(model.AppliedSettingsText))
            {
                AddAnnotation(plot, model.AppliedSettingsText, Alignment.UpperLeft);
            }

            if (!string.IsNullOrEmpty(model.ScaleText))
            {
                AddAnnotation(plot, model.ScaleText, Alignment.UpperRight);
            }

            if (includeNotes && model.Notes.Count > 0)
            {
                AddAnnotation(plot, string.Join("\n", model.Notes), Alignment.LowerLeft);
            }

            var legendNames = model.Series.Where(s => s.Visible && !string.IsNullOrEmpty(s.Name)).Select(s => s.Name).ToList();
            if (legendNames.Count > 0)
            {
                plot.ShowLegend(Alignment.LowerRight);
            }
            else
            {
                plot.HideLegend();
            }

            // タイトル、軸の名前、凡例に、日本語の文字を描けるフォントを選ぶ
            plot.Font.Automatic();
            if (legendNames.Count > 0)
            {
                plot.Legend.FontName = Fonts.Detect(string.Join(" ", legendNames));
            }
        }

        /// <summary>注記を足す。注記には Font.Automatic が効かないので、文字を描けるフォントを個別に選ぶ（日本語が □ にならないように）。</summary>
        private static void AddAnnotation(Plot plot, string text, Alignment alignment)
        {
            var annotation = plot.Add.Annotation(text, alignment);
            annotation.LabelFontName = Fonts.Detect(text);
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
            if (s.IsEvenlySpaced && (s.Style == SeriesStyle.Line || s.Style == SeriesStyle.DashedLine))
            {
                // 等間隔の系列は Signal（間引きを部品が行い、大量の点でも速い）。重ねるときの 2 つ目は破線
                var sig = plot.Add.Signal(s.Y, s.EvenStepX!.Value);
                sig.Data.XOffset = s.EvenStartX!.Value;
                sig.Color = color;
                sig.LineWidth = s.LineWidth;
                sig.LegendText = s.Name;
                if (s.Style == SeriesStyle.DashedLine)
                {
                    sig.LinePattern = LinePattern.Dashed;
                }

                return;
            }

            var sc = plot.Add.Scatter(s.X, s.Y);
            sc.Color = color;
            sc.LegendText = s.Name;
            switch (s.Style)
            {
                case SeriesStyle.Line:
                    sc.LineWidth = s.LineWidth;
                    sc.MarkerSize = 0;
                    break;
                case SeriesStyle.Points:
                    sc.LineWidth = 0;
                    sc.MarkerSize = s.MarkerSize;
                    sc.MarkerShape = MarkerShape.FilledSquare;
                    break;
                case SeriesStyle.DashedLine:
                    sc.LineWidth = s.LineWidth;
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
