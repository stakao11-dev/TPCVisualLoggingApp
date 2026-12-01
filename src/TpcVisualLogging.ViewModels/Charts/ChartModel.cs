using System;
using System.Collections.Generic;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.ViewModels.Charts
{
    /// <summary>
    /// グラフのモデル（data-model §4、research R14）。グラフの部品に依存しない描画の指示。
    /// ViewModel のテスト（ADR-013 の段 2）は、これを比べる。描くのは Plotting の部品。
    /// </summary>
    public sealed class ChartModel
    {
        public ChartModel(string name, string title, ChartAxis xAxis, ChartAxis yAxis, IReadOnlyList<ChartSeries> series,
            bool equalAspect = false, string? appliedSettingsText = null, string? scaleText = null, IReadOnlyList<string>? notes = null)
        {
            Name = name;
            Title = title;
            XAxis = xAxis;
            YAxis = yAxis;
            Series = series ?? Array.Empty<ChartSeries>();
            EqualAspect = equalAspect;
            AppliedSettingsText = appliedSettingsText ?? string.Empty;
            ScaleText = scaleText ?? string.Empty;
            Notes = notes ?? Array.Empty<string>();
        }

        /// <summary>グラフの名前（AutomationId の Analysis.Chart.&lt;名前&gt;。例: Main、Locus、L）。</summary>
        public string Name { get; }

        /// <summary>タイトル（解析の名前、最後に計算した日時、ファイル名。FR-016）。改行で区切る。</summary>
        public string Title { get; }

        public ChartAxis XAxis { get; }

        public ChartAxis YAxis { get; }

        public IReadOnlyList<ChartSeries> Series { get; }

        /// <summary>縦横を同じ縮尺にするか（真円精度。FR-026）。</summary>
        public bool EqualAspect { get; }

        /// <summary>グラフに出す、計算に使った解析の設定（FR-016a）。</summary>
        public string AppliedSettingsText { get; }

        /// <summary>今の目盛の値（FR-038）。</summary>
        public string ScaleText { get; }

        /// <summary>注記（量子化誤差、TPC-Excel との違いなど）。</summary>
        public IReadOnlyList<string> Notes { get; }
    }

    /// <summary>グラフの軸。</summary>
    public sealed class ChartAxis
    {
        public ChartAxis(string label, AxisRange? range = null, bool showTickLabels = true)
        {
            Label = label;
            Range = range;
            ShowTickLabels = showTickLabels;
        }

        public string Label { get; }

        /// <summary>範囲。null なら自動。</summary>
        public AxisRange? Range { get; }

        /// <summary>目盛の数値を出すか（真円精度は出さない。FR-026）。</summary>
        public bool ShowTickLabels { get; }
    }

    /// <summary>系列の描き方。</summary>
    public enum SeriesStyle
    {
        /// <summary>線で結ぶ。</summary>
        Line,

        /// <summary>点だけ。</summary>
        Points,

        /// <summary>破線（真円精度の理想円 ± スケール）。</summary>
        DashedLine,

        /// <summary>白抜きの丸の印（真円精度のスタート点）。</summary>
        OpenCircle,
    }

    /// <summary>グラフの系列。</summary>
    public sealed class ChartSeries
    {
        public ChartSeries(string name, double[] x, double[] y, SeriesStyle style, int colorIndex,
            float markerSize = 3, bool visible = true, double? evenStartX = null, double? evenStepX = null)
        {
            if (x == null || y == null || x.Length != y.Length)
            {
                throw new ArgumentException("X と Y の点の数が違う。");
            }

            Name = name;
            X = x;
            Y = y;
            Style = style;
            ColorIndex = colorIndex;
            MarkerSize = markerSize;
            Visible = visible;
            EvenStartX = evenStartX;
            EvenStepX = evenStepX;
        }

        /// <summary>凡例に出す名前。</summary>
        public string Name { get; }

        public double[] X { get; }

        public double[] Y { get; }

        public SeriesStyle Style { get; }

        /// <summary>色の番号（Plotting の部品が色に直す）。</summary>
        public int ColorIndex { get; }

        public float MarkerSize { get; }

        /// <summary>表示するか（サーボ応答精度の列ごとの表示・非表示。FR-019）。</summary>
        public bool Visible { get; }

        /// <summary>横軸が等間隔なら、その始まり（間引きの速い描き方を使える）。</summary>
        public double? EvenStartX { get; }

        /// <summary>横軸が等間隔なら、その間隔。</summary>
        public double? EvenStepX { get; }

        public bool IsEvenlySpaced => EvenStartX.HasValue && EvenStepX.HasValue;
    }
}
