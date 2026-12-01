using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TpcVisualLogging.Data.Csv
{
    /// <summary>
    /// CSV の読み込み（contracts/data-csv.md「読み込む CSV」、research R7）。
    /// 1 行ずつ読み、正規表現を使わない。値の欠けや読めない値が 1 つでもあれば、データを作らずに理由をまとめて返す（FR-009）。
    /// </summary>
    public sealed class CsvImporter : IDatasetSource
    {
        /// <summary>TPC-Excel の RemoveHeaderRows と同じく、説明行は先頭から続く 5 行まで。</summary>
        public const int MaxHeaderLines = 5;

        private const int CheckInterval = 4096;

        private readonly string _path;

        public CsvImporter(string path)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
        }

        public Task<ImportResult> LoadAsync(IProgress<double>? progress, CancellationToken cancellationToken)
        {
            return Task.Run(
                () =>
                {
                    using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
                    return Import(stream, Path.GetFileName(_path), progress, cancellationToken);
                },
                cancellationToken);
        }

        /// <summary>ストリームから読む（テストと、状態のファイルの中のデータの読み込みに使う）。</summary>
        public static ImportResult Import(Stream stream, string fileName, IProgress<double>? progress, CancellationToken cancellationToken)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            cancellationToken.ThrowIfCancellationRequested();
            EncodingSetup.Register();

            var encoding = DetectEncoding(stream);
            long length = stream.CanSeek ? Math.Max(1, stream.Length) : 1;
            var errors = new ErrorCollector();

            try
            {
                using var reader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: false, bufferSize: 1 << 16, leaveOpen: true);
                return ReadLines(reader, stream, length, fileName, errors, progress, cancellationToken);
            }
            catch (DecoderFallbackException)
            {
                return ImportResult.Failure(new[] { new ImportError(ImportErrorKind.UnreadableEncoding, 0) }, 1);
            }
        }

        private static Encoding DetectEncoding(Stream stream)
        {
            // UTF-8 の BOM があれば UTF-8、なければ Shift_JIS（contracts/data-csv.md）
            if (stream.CanSeek)
            {
                long start = stream.Position;
                var bom = new byte[3];
                int read = stream.Read(bom, 0, 3);
                if (read == 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF)
                {
                    return new UTF8Encoding(false, true);
                }

                stream.Position = start;
            }

            return Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        }

        private static ImportResult ReadLines(StreamReader reader, Stream stream, long length, string fileName,
            ErrorCollector errors, IProgress<double>? progress, CancellationToken cancellationToken)
        {
            var headerLines = new List<string>();
            string[]? headerFields = null;
            List<double>[]? columns = null;
            int columnCount = -1;
            int lineNumber = 0;
            int pendingEmptyLines = 0;
            int firstPendingEmptyLine = 0;
            bool inHeader = true;
            bool anyContent = false;
            int dataRows = 0;

            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                lineNumber++;
                if (lineNumber % CheckInterval == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    progress?.Report(Math.Min(0.99, (double)stream.Position / length));
                }

                if (line.Trim().Length == 0)
                {
                    // 空の行。最後に続く空の行はデータの終わりとみなし、途中の空の行は誤りにする（後で決める）
                    inHeader = false;
                    if (pendingEmptyLines == 0)
                    {
                        firstPendingEmptyLine = lineNumber;
                    }

                    pendingEmptyLines++;
                    continue;
                }

                anyContent = true;
                string[] fields = line.Split(',');

                if (inHeader && headerLines.Count < MaxHeaderLines && IsHeaderLine(fields))
                {
                    headerLines.Add(line);
                    headerFields ??= fields;
                    continue;
                }

                inHeader = false;

                if (pendingEmptyLines > 0)
                {
                    for (int i = 0; i < pendingEmptyLines; i++)
                    {
                        errors.Add(new ImportError(ImportErrorKind.EmptyLine, firstPendingEmptyLine + i));
                    }

                    pendingEmptyLines = 0;
                }

                if (columns == null)
                {
                    columnCount = fields.Length;
                    columns = new List<double>[columnCount];
                    for (int c = 0; c < columnCount; c++)
                    {
                        columns[c] = new List<double>();
                    }
                }

                dataRows++;
                if (fields.Length != columnCount)
                {
                    errors.Add(new ImportError(ImportErrorKind.ColumnCountMismatch, lineNumber));
                    continue;
                }

                for (int c = 0; c < columnCount; c++)
                {
                    string field = fields[c].Trim();
                    if (field.Length == 0)
                    {
                        errors.Add(new ImportError(ImportErrorKind.MissingValue, lineNumber, c + 1));
                        continue;
                    }

                    if (!TryParseDecimal(field, out double value))
                    {
                        errors.Add(new ImportError(ImportErrorKind.NotNumber, lineNumber, c + 1));
                        continue;
                    }

                    if (errors.Count == 0)
                    {
                        columns[c].Add(value);
                    }
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (!anyContent)
            {
                return ImportResult.Failure(new[] { new ImportError(ImportErrorKind.EmptyFile, 0) }, 1);
            }

            if (dataRows == 0)
            {
                return ImportResult.Failure(new[] { new ImportError(ImportErrorKind.NoDataRows, 0) }, 1);
            }

            if (errors.Count > 0)
            {
                return ImportResult.Failure(errors.Stored, errors.Count);
            }

            progress?.Report(1.0);
            return ImportResult.Success(BuildDataset(fileName, headerLines, headerFields, columns!));
        }

        private static Dataset BuildDataset(string fileName, List<string> headerLines, string[]? headerFields, List<double>[] columns)
        {
            var result = new List<Column>(columns.Length);
            for (int c = 0; c < columns.Length; c++)
            {
                string? headerText = headerFields != null && c < headerFields.Length ? headerFields[c].Trim() : null;
                // 説明行からの見分けは US2（HeaderParser）で足す。ここでは役割を Unknown にしておく
                result.Add(Column.FromDecimals(c, headerText, ColumnRole.Unknown(), columns[c].ToArray()));
            }

            var format = columns.Length == 2 ? SourceFormat.TwoColumn : SourceFormat.NoHeaderMultiColumn;
            return new Dataset(Guid.NewGuid(), fileName, format, headerLines, result);
        }

        /// <summary>空でも数値でもない値を 1 つでも含む行（TPC-Excel の IsHeaderRow と同じ判定）。</summary>
        private static bool IsHeaderLine(string[] fields)
        {
            foreach (var f in fields)
            {
                string t = f.Trim();
                if (t.Length > 0 && !TryParseDecimal(t, out _))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryParseDecimal(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        /// <summary>理由は MaxStoredErrors 件まで持ち、件数はすべて数える。</summary>
        private sealed class ErrorCollector
        {
            private readonly List<ImportError> _stored = new List<ImportError>();

            public int Count { get; private set; }

            public IReadOnlyList<ImportError> Stored => _stored;

            public void Add(ImportError error)
            {
                Count++;
                if (_stored.Count < ImportResult.MaxStoredErrors)
                {
                    _stored.Add(error);
                }
            }
        }
    }
}
