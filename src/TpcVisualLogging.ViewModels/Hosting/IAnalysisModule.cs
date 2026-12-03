using System;
using System.Collections.Generic;
using TpcVisualLogging.Data;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>
    /// 解析のモジュール（contracts/analysis-module.md「ViewModel の層」）。
    /// 新しい解析は、この実装と ViewModel と画面を足すだけで加えられる。既存のクラスは書き換えない（原則 III）。
    /// 状態のファイルとの読み書き（SaveSettings / LoadSettings）は US5 で足す。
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
