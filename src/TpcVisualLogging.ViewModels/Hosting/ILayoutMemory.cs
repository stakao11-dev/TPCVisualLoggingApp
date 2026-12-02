using System.Collections.Generic;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>
    /// 画面の中のグラフの境界の位置（割合）を覚えておく入れ物（MVP の確認 #22）。
    /// WPF のタブは、切り替えると中身の画面を作り直すので、動かした境界をタブを切り替えても残すために ViewModel が持つ。
    /// アプリを閉じると消える（状態のファイルには入れない）。
    /// </summary>
    public interface ILayoutMemory
    {
        /// <summary>境界の名前 → 列（または行）ごとの割合。</summary>
        IDictionary<string, double[]> SplitLayout { get; }
    }
}
