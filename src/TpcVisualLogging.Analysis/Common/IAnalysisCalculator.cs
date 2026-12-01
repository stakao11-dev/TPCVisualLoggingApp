using System.Collections.Generic;
using System.Threading;

namespace TpcVisualLogging.Analysis.Common
{
    /// <summary>
    /// 解析の計算（contracts/analysis-module.md「計算の層」）。画面に依存しない純粋な計算（constitution 原則 III）。
    /// 同じ入力なら同じ結果になる。
    /// </summary>
    public interface IAnalysisCalculator<TSettings, TResult>
    {
        /// <summary>設定を検査する。誤りがあれば理由の一覧（空なら通る）。</summary>
        IReadOnlyList<SettingsError> Validate(TSettings settings, AnalysisInput input);

        /// <summary>計算する。取り消せる。</summary>
        TResult Calculate(TSettings settings, AnalysisInput input, CancellationToken cancellationToken);
    }
}
