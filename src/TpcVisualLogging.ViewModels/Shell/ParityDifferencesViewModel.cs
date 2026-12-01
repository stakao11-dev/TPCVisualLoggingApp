using System.Collections.Generic;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>
    /// 「ヘルプ」→「TPC-Excel との違い」の一覧（T060。FR-044、research R19、constitution 原則 II）。
    /// 計算を TPC-Excel から意図して変えたところを、spec と画面の両方に示す。
    /// </summary>
    public sealed class ParityDifferencesViewModel
    {
        public string Title => Text.Get("ParityDiff_Title");

        public string Intro => Text.Get("ParityDiff_Intro");

        public IReadOnlyList<string> Items { get; } = new[]
        {
            Text.Get("ParityDiff_QuirkA"),
            Text.Get("ParityDiff_QuirkB"),
            Text.Get("ParityDiff_PointLimit"),
            Text.Get("ParityDiff_MissingValues"),
            Text.Get("ParityDiff_NotIncluded"),
        };
    }
}
