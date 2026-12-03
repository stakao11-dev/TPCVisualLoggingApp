using System.Collections.Generic;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>
    /// 画面の中のグラフの並び（境界の位置と、1 つだけ広く出しているグラフ）を覚えておく入れ物（MVP の確認 #22、ADR-020）。
    /// WPF のタブは、切り替えると中身の画面を作り直すので、タブを切り替えても残すために ViewModel が持つ。
    /// アプリを閉じると消える（状態のファイルには入れない）。
    /// </summary>
    public interface ILayoutMemory
    {
        /// <summary>境界の名前 → 列（または行）ごとの割合。</summary>
        IDictionary<string, double[]> SplitLayout { get; }

        /// <summary>
        /// グラフの場所いっぱいに出しているグラフの名前（<c>ChartModel.Name</c>）。null ならすべてのグラフを出す（FR-031、FR-031a）。
        /// 見え方だけの切り替えで、目盛と計算の結果は変えない。
        /// </summary>
        string? MaximizedChart { get; set; }
    }

    /// <summary><see cref="ILayoutMemory"/> の操作。</summary>
    public static class LayoutMemoryExtensions
    {
        /// <summary>
        /// グラフの隅の「最大化／元に戻す」を押した（ADR-020）。そのグラフを大きくしていればすべてに戻し、
        /// そうでなければそのグラフだけを大きくする（別のグラフを大きくしていたら移る）。
        /// </summary>
        public static void ToggleMaximizedChart(this ILayoutMemory memory, string chartName) =>
            memory.MaximizedChart = memory.MaximizedChart == chartName ? null : chartName;
    }
}
