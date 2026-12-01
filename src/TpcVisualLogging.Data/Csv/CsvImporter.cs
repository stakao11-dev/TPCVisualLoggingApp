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
            ParsedHeader? headerKinds = null;
            ParsedHeader? parsed = null;
            ColumnBuffer[]? columns = null;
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

                // 説明行の判定は、最初の説明行で分かった列の型に従う（9ch 形式の 16 進や日時の値を説明行と取り違えないため）
                if (inHeader && headerLines.Count < MaxHeaderLines && IsHeaderLine(fields, headerKinds))
                {
                    headerLines.Add(line);
                    if (headerFields == null)
                    {
                        headerFields = fields;
                        headerKinds = HeaderParser.Parse(fields, fields.Length);
                    }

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
                    // 列の数は説明行に合わせる。説明行がなければ 1 行目に合わせる（contracts/data-csv.md「読み込めないとき」）
                    columnCount = headerFields?.Length ?? fields.Length;
                    parsed = HeaderParser.Parse(headerFields, columnCount);
                    columns = new ColumnBuffer[columnCount];
                    for (int c = 0; c < columnCount; c++)
                    {
                        columns[c] = new ColumnBuffer(parsed.Columns[c].ValueKind);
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

                    var error = columns[c].TryAdd(field, store: errors.Count == 0);
                    if (error.HasValue)
                    {
                        errors.Add(new ImportError(error.Value, lineNumber, c + 1));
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
            return ImportResult.Success(BuildDataset(fileName, headerLines, parsed!, columns!));
        }

        private static Dataset BuildDataset(string fileName, List<string> headerLines, ParsedHeader parsed, ColumnBuffer[] columns)
        {
            var result = new List<Column>(columns.Length);
            for (int c = 0; c < columns.Length; c++)
            {
                var header = parsed.Columns[c];
                result.Add(columns[c].ToColumn(c, header.Text, header.Role));
            }

            return new Dataset(Guid.NewGuid(), fileName, parsed.Format, headerLines, result);
        }

        /// <summary>
        /// 空でも値でもない値を 1 つでも含む行（TPC-Excel の IsHeaderRow と同じ判定）。
        /// 「値」かどうかは列の型で決める。最初の説明行の前（<paramref name="kinds"/> が null）は 10 進の数だけを値とみなす。
        /// </summary>
        private static bool IsHeaderLine(string[] fields, ParsedHeader? kinds)
        {
            for (int c = 0; c < fields.Length; c++)
            {
                string t = fields[c].Trim();
                if (t.Length == 0)
                {
                    continue;
                }

                var kind = kinds != null && c < kinds.Columns.Count ? kinds.Columns[c].ValueKind : ValueKind.Decimal;
                if (!IsValue(t, kind))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsValue(string text, ValueKind kind) => kind switch
        {
            ValueKind.Hex => TryParseHex(text, out _),
            ValueKind.Time => TryParseTime(text, out _),
            _ => TryParseDecimal(text, out _),
        };

        private static bool TryParseDecimal(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        /// <summary>時計（TIM）の列の書き方（contracts/data-csv.md「値の型」）。</summary>
        public const string TimeFormat = "yyyy/MM/dd HH:mm:ss";

        /// <summary>16 進（<c>0x</c> なし。8 桁まで。contracts/data-csv.md「値の型」）。</summary>
        internal static bool TryParseHex(string text, out uint value)
        {
            value = 0;
            return text.Length > 0 && text.Length <= 8 &&
                uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>日時（<c>yyyy/MM/dd HH:mm:ss</c>）。</summary>
        internal static bool TryParseTime(string text, out DateTime value) =>
            DateTime.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out value);

        /// <summary>1 列の値を型に従ってためる。</summary>
        private sealed class ColumnBuffer
        {
            private readonly ValueKind _kind;
            private readonly List<double>? _decimals;
            private readonly List<uint>? _hex;
            private readonly List<DateTime>? _times;

            public ColumnBuffer(ValueKind kind)
            {
                _kind = kind;
                switch (kind)
                {
                    case ValueKind.Hex:
                        _hex = new List<uint>();
                        break;
                    case ValueKind.Time:
                        _times = new List<DateTime>();
                        break;
                    default:
                        _decimals = new List<double>();
                        break;
                }
            }

            /// <summary>値を読んで足す。読めなければ理由を返す。<paramref name="store"/> が false なら読むだけ（誤りが出たあとは値を持たない）。</summary>
            public ImportErrorKind? TryAdd(string field, bool store)
            {
                switch (_kind)
                {
                    case ValueKind.Hex:
                        if (!TryParseHex(field, out uint h))
                        {
                            return ImportErrorKind.InvalidHex;
                        }

                        if (store)
                        {
                            _hex!.Add(h);
                        }

                        return null;
                    case ValueKind.Time:
                        if (!TryParseTime(field, out DateTime t))
                        {
                            return ImportErrorKind.InvalidTime;
                        }

                        if (store)
                        {
                            _times!.Add(t);
                        }

                        return null;
                    default:
                        if (!TryParseDecimal(field, out double d))
                        {
                            return ImportErrorKind.NotNumber;
                        }

                        if (store)
                        {
                            _decimals!.Add(d);
                        }

                        return null;
                }
            }

            public Column ToColumn(int index, string? headerText, ColumnRole role) => _kind switch
            {
                ValueKind.Hex => Column.FromHex(index, headerText, role, _hex!.ToArray()),
                ValueKind.Time => Column.FromTimes(index, headerText, role, _times!.ToArray()),
                _ => Column.FromDecimals(index, headerText, role, _decimals!.ToArray()),
            };
        }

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
