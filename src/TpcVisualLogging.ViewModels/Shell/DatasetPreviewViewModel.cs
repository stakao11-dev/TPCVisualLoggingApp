using System;
using System.Collections.Generic;
using System.Linq;
using TpcVisualLogging.Data;
using TpcVisualLogging.ViewModels.Charts;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>
    /// 読み込んだデータの X-Y の軌跡と、列の名前（FR-010、FR-002）。どの解析よりも先に見られる。
    /// 1 列目と 2 列目（Decimal の列の先頭の 2 つ）を X、Y として描く（TPC-Excel の簡易軌跡と同じ）。
    /// </summary>
    public sealed class DatasetPreviewViewModel
    {
        public DatasetPreviewViewModel(Dataset dataset)
        {
            Dataset = dataset ?? throw new ArgumentNullException(nameof(dataset));
            ColumnNames = dataset.Columns
                .Select(c => c.HeaderText ?? Text.Format("Column_Unnamed", c.Index + 1))
                .ToList();

            var decimals = dataset.Columns.Where(c => c.Decimals != null).Take(2).ToList();
            var series = new List<ChartSeries>();
            string xLabel = "X";
            string yLabel = "Y";
            if (decimals.Count == 2)
            {
                series.Add(new ChartSeries(dataset.DisplayName, decimals[0].Decimals!, decimals[1].Decimals!, SeriesStyle.Points, 0, markerSize: 2));
                xLabel = ColumnNames[decimals[0].Index];
                yLabel = ColumnNames[decimals[1].Index];
            }

            Chart = new ChartModel(
                "Preview",
                Text.Get("Preview_Header") + "\n" + dataset.SourceFileName,
                new ChartAxis(xLabel),
                new ChartAxis(yLabel),
                series);
        }

        public Dataset Dataset { get; }

        /// <summary>列の名前（説明行の文字はそのまま。訳さない。FR-046）。説明行のない列は「列 n」。</summary>
        public IReadOnlyList<string> ColumnNames { get; }

        public ChartModel Chart { get; }
    }
}
