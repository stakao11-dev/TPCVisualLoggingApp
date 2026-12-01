using System;
using System.Collections.Generic;

namespace TpcVisualLogging.Data.Csv
{
    /// <summary>読み込めなかった理由の種類（data-model §1）。</summary>
    public enum ImportErrorKind
    {
        MissingValue,
        EmptyLine,
        ColumnCountMismatch,
        NotNumber,
        InvalidHex,
        InvalidTime,
        EmptyFile,
        NoDataRows,
        UnreadableEncoding,
    }

    /// <summary>読み込めなかった理由の 1 件。行と列は 1 始まり（説明行も数える）。</summary>
    public sealed class ImportError
    {
        public ImportError(ImportErrorKind kind, int lineNumber, int? columnNumber = null)
        {
            Kind = kind;
            LineNumber = lineNumber;
            ColumnNumber = columnNumber;
        }

        public ImportErrorKind Kind { get; }

        /// <summary>ファイルの中の行の番号（1 始まり。説明行も数える）。ファイル全体の誤りは 0。</summary>
        public int LineNumber { get; }

        /// <summary>列の番号（1 始まり）。行全体の誤りは null。</summary>
        public int? ColumnNumber { get; }

        public override string ToString() => $"{Kind} line {LineNumber}" + (ColumnNumber.HasValue ? $" column {ColumnNumber}" : string.Empty);
    }

    /// <summary>
    /// 読み込みの結果。<see cref="Dataset"/> か、読み込めなかった理由の一覧のどちらか（FR-009）。
    /// 理由は <see cref="MaxStoredErrors"/> 件まで持ち、件数は <see cref="TotalErrorCount"/> で数える。
    /// </summary>
    public sealed class ImportResult
    {
        public const int MaxStoredErrors = 1000;

        private ImportResult(Dataset? dataset, IReadOnlyList<ImportError> errors, int totalErrorCount)
        {
            Dataset = dataset;
            Errors = errors;
            TotalErrorCount = totalErrorCount;
        }

        public static ImportResult Success(Dataset dataset) =>
            new ImportResult(dataset ?? throw new ArgumentNullException(nameof(dataset)), Array.Empty<ImportError>(), 0);

        public static ImportResult Failure(IReadOnlyList<ImportError> errors, int totalErrorCount) =>
            new ImportResult(null, errors ?? throw new ArgumentNullException(nameof(errors)), totalErrorCount);

        public Dataset? Dataset { get; }

        public IReadOnlyList<ImportError> Errors { get; }

        public int TotalErrorCount { get; }

        public bool IsSuccess => Dataset != null;
    }
}
