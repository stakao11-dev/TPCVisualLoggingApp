using System;
using System.Collections.Generic;
using System.Text.Json;
using TpcVisualLogging.Data;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>
    /// 解析のモジュール（contracts/analysis-module.md「ViewModel の層」）。
    /// 新しい解析は、この実装と ViewModel と画面を足すだけで加えられる。既存のクラスは書き換えない（原則 III）。
    /// </summary>
    public interface IAnalysisModule
    {
        /// <summary>解析の Id（"ServoResponse" など）。状態のファイルの kind にも使う。</summary>
        string Id { get; }

        /// <summary>解析の名前の Localization のキー。</summary>
        string DisplayNameKey { get; }

        /// <summary>メニューに並べる順。</summary>
        int Order { get; }

        /// <summary>解析に使う列の決まり。</summary>
        ColumnRequirement Columns { get; }

        AnalysisViewModelBase CreateViewModel(AnalysisContext context);

        /// <summary>
        /// 状態のファイルに書く解析の設定（T104。contracts/state-file.md の session.json）。
        /// <c>{ "inputSettings": {…入力欄の値…}, "appliedSettings": {…計算に使った値…} | null }</c> の形で返す。
        /// 項目は解析ごとに決める。数値は言語によらない JSON の数値で書き、読めない入力欄は null にする。
        /// 列、目盛、比べる組み合わせは、どの解析にも共通なので呼ぶ側が書く。
        /// </summary>
        JsonElement SaveSettings(AnalysisViewModelBase vm);

        /// <summary>
        /// <see cref="SaveSettings"/> の形の設定を ViewModel に戻す。入力欄に値を入れ、計算に使った設定を
        /// <see cref="AnalysisViewModelBase.RestoreAppliedAsync"/> で計算し直せるように渡す。知らない項目は読み飛ばし、ない項目は空にする（FR-040）。
        /// </summary>
        void LoadSettings(AnalysisViewModelBase vm, JsonElement settings);
    }

    /// <summary>ViewModel を作るときに渡すもの。</summary>
    public sealed class AnalysisContext
    {
        public AnalysisContext(Dataset? dataset = null, Func<DateTime>? clock = null)
        {
            Dataset = dataset;
            Clock = clock ?? (() => DateTime.Now);
        }

        /// <summary>初めから入れておくデータ（テストや状態のファイルから開くとき）。解析を先に選んで作るときは null（ADR-016）。</summary>
        public Dataset? Dataset { get; }

        /// <summary>今の日時（テストで差し替える）。</summary>
        public Func<DateTime> Clock { get; }
    }
}
