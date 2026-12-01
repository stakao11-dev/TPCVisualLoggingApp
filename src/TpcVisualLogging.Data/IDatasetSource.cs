using System;
using System.Threading;
using System.Threading.Tasks;
using TpcVisualLogging.Data.Csv;

namespace TpcVisualLogging.Data
{
    /// <summary>
    /// データを作る入口（data-model §1、constitution 原則 III）。
    /// spec 001 の実装は CSV の読み込み（<see cref="CsvImporter"/>）だけ。spec 002 の取得も、同じ入口から加える。
    /// ViewModel はこのインターフェイスだけを使う。
    /// </summary>
    public interface IDatasetSource
    {
        /// <summary>データを作る。進み具合は 0〜1 で知らせる。取り消せる。</summary>
        Task<ImportResult> LoadAsync(IProgress<double>? progress, CancellationToken cancellationToken);
    }
}
