using System;
using System.Collections.Generic;
using System.Linq;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.ViewModels.Charts
{
    /// <summary>
    /// 「並べる」ときに、左右のグラフの自動の軸を同じ範囲にそろえる（FR-033、spec の Edge Cases「比べる 2 つのデータの点数や範囲が違う」）。
    /// 利用者が目盛で決めた軸は、もともと共通の ScaleState から来るので、そのまま使う。
    /// </summary>
    public static class ChartHarmonizer
    {
        /// <summary>データから範囲を決めるときに、前後に足す余白（範囲の幅に対する割合）。</summary>
        public const double Margin = 0.03;

        /// <summary>
        /// <paramref name="mine"/> の各グラフについて、同じ名前の <paramref name="peer"/> のグラフと、自動の軸の範囲を合わせたものを返す。
        /// </summary>
        public static IReadOnlyList<ChartModel> Harmonize(IReadOnlyList<ChartModel> mine, IReadOnlyList<ChartModel> peer)
        {
            if (mine.Count == 0 || peer.Count == 0)
            {
                return mine;
            }

            var result = new List<ChartModel>(mine.Count);
            foreach (var chart in mine)
            {
                var other = peer.FirstOrDefault(p => p.Name == chart.Name);
                if (other == null)
                {
                    result.Add(chart);
                    continue;
                }

                var x = Union(chart, other, horizontal: true);
                var y = Union(chart, other, horizontal: false);
                result.Add(chart.WithAxes(
                    x.HasValue ? chart.XAxis.WithAutoRange(x.Value) : chart.XAxis,
                    y.HasValue ? chart.YAxis.WithAutoRange(y.Value) : chart.YAxis));
            }

            return result;
        }

        /// <summary>両方の軸が自動なら、両方の範囲を含む範囲。どちらかが目盛で決めた範囲なら null（そのまま）。</summary>
        private static AxisRange? Union(ChartModel a, ChartModel b, bool horizontal)
        {
            var axisA = horizontal ? a.XAxis : a.YAxis;
            var axisB = horizontal ? b.XAxis : b.YAxis;
            if (!axisA.IsAuto || !axisB.IsAuto)
            {
                return null;
            }

            var ra = axisA.Range ?? Extent(a, horizontal);
            var rb = axisB.Range ?? Extent(b, horizontal);
            if (!ra.HasValue || !rb.HasValue)
            {
                return null;
            }

            return new AxisRange(Math.Min(ra.Value.Min, rb.Value.Min), Math.Max(ra.Value.Max, rb.Value.Max));
        }

        /// <summary>表示する系列の値の範囲に、少しの余白を足したもの。値がなければ null。</summary>
        public static AxisRange? Extent(ChartModel chart, bool horizontal)
        {
            double min = double.PositiveInfinity;
            double max = double.NegativeInfinity;
            foreach (var s in chart.Series.Where(s => s.Visible))
            {
                var values = horizontal ? s.X : s.Y;
                foreach (var v in values)
                {
                    if (double.IsNaN(v) || double.IsInfinity(v))
                    {
                        continue;
                    }

                    if (v < min)
                    {
                        min = v;
                    }

                    if (v > max)
                    {
                        max = v;
                    }
                }
            }

            if (min > max)
            {
                return null;
            }

            double span = max - min;
            double pad = span > 0 ? span * Margin : Math.Max(1, Math.Abs(min) * Margin);
            return new AxisRange(min - pad, max + pad);
        }
    }
}
