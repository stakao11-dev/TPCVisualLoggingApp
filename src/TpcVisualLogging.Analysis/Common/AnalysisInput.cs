using System;
using System.Collections.Generic;
using System.Linq;

namespace TpcVisualLogging.Analysis.Common
{
    /// <summary>
    /// 解析に渡す値（選んだ列の値と点の数）。Dataset そのものは渡さない（取得の部品や製品を意識しない。原則 III）。
    /// </summary>
    public sealed class AnalysisInput
    {
        public AnalysisInput(IReadOnlyList<double[]> series)
        {
            if (series == null || series.Count == 0)
            {
                throw new ArgumentException("列が 1 つもない。", nameof(series));
            }

            int count = series[0].Length;
            if (series.Any(s => s == null || s.Length != count))
            {
                throw new ArgumentException("列ごとに点の数が違う。", nameof(series));
            }

            Series = series;
            PointCount = count;
        }

        public AnalysisInput(params double[][] series)
            : this((IReadOnlyList<double[]>)series)
        {
        }

        /// <summary>選んだ列の値（解析ごとに順番が決まっている。例: 真円精度は X、Y）。</summary>
        public IReadOnlyList<double[]> Series { get; }

        public int PointCount { get; }
    }

    /// <summary>設定の誤り。画面の文字は ViewModel が Localization から作る。</summary>
    public sealed class SettingsError
    {
        public SettingsError(string field, SettingsErrorCode code)
        {
            Field = field;
            Code = code;
        }

        /// <summary>誤りのある設定の名前（例: "ControlCycleMs"）。</summary>
        public string Field { get; }

        public SettingsErrorCode Code { get; }

        public override string ToString() => $"{Field}: {Code}";
    }

    public enum SettingsErrorCode
    {
        /// <summary>0 より大きい値が要る。</summary>
        MustBePositive,

        /// <summary>数値でない（NaN、無限大）。</summary>
        NotFinite,

        /// <summary>基準直線の始点と終点が同じ。</summary>
        LineStartEqualsEnd,

        /// <summary>範囲がデータの外、または開始が終了より後。</summary>
        RangeOutOfData,

        /// <summary>データの点が足りない。</summary>
        NotEnoughPoints,

        /// <summary>解析に使う列が選ばれていない。</summary>
        ColumnsNotSelected,

        /// <summary>まだデータを読み込んでいない（ADR-016）。</summary>
        NoData,
    }
}
