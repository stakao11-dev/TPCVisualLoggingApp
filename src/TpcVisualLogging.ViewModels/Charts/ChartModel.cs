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

        /// <summary>軸だけを変えたものを作る。</summary>
        public ChartModel WithAxes(ChartAxis xAxis, ChartAxis yAxis) =>
            new ChartModel(Name, Title, xAxis, yAxis, Series, EqualAspect, AppliedSettingsText, ScaleText, Notes);
    }

    /// <summary>グラフの軸。</summary>
    public sealed class ChartAxis
    {
        /// <param name="label">軸の名前。</param>
        /// <param name="range">利用者が目盛で決めた範囲。null なら自動。</param>
        /// <param name="showTickLabels">目盛の数値を出すか。</param>
        /// <param name="defaultRange">自動のときの初めの範囲（真円精度の ±7R/6 など）。null ならデータに合わせる。</param>
        /// <param name="scaleKey">目盛（ScaleState）の軸の名前（例: "Time"）。マウスで変えた範囲を書き戻す先（FR-035）。null なら書き戻さない。</param>
        public ChartAxis(string label, AxisRange? range = null, bool showTickLabels = true, AxisRange? defaultRange = null, string? scaleKey = null)
        {
            Label = label;
            ScaleKey = scaleKey;
            Range = range ?? defaultRange;
            IsAuto = range == null;
            ShowTickLabels = showTickLabels;
        }

        public string Label { get; }

        /// <summary>目盛の軸の名前（マウスで変えた範囲の書き戻し先）。null なら目盛とつながっていない（X-Y の軌跡の下見など）。</summary>
        public string? ScaleKey { get; }

        /// <summary>描く範囲。null ならデータに合わせる。</summary>
        public AxisRange? Range { get; }

        /// <summary>
        /// 利用者が目盛で範囲を決めていない（自動）か。比べるときは、自動の軸を 2 つのデータの両方が入る範囲にそろえる（spec の Edge Cases）。
        /// </summary>
        public bool IsAuto { get; }

        /// <summary>自動の軸の範囲を変えたものを作る（比べるときにそろえるため）。</summary>
        public ChartAxis WithAutoRange(AxisRange range) => new ChartAxis(Label, null, ShowTickLabels, range, ScaleKey);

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
            float markerSize = 3, bool visible = true, double? evenStartX = null, double? evenStepX = null, float lineWidth = 1)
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
            LineWidth = lineWidth;
        }

        /// <summary>
        /// 線の太さ（線と破線のとき）。重ねたときは、下に描く 1 つ目を太く、上に描く 2 つ目を細くして、重なっても両方が見えるようにする（MVP の確認 #19）。
        /// </summary>
        public float LineWidth { get; }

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
