using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace TpcVisualLogging.Data.Csv
{
    /// <summary>
    /// アプリが書くデータの CSV（T102。contracts/data-csv.md「アプリが書くデータの CSV」、FR-041、research R10）。
    /// 状態のファイルの <c>data/</c> に入れる。アプリの読み込み（<see cref="CsvImporter"/>）でそのまま読める形にする。
    /// - UTF-8（BOM 付き。BOM がなければ Shift_JIS と読む規則なので、ZIP から取り出したファイルも UTF-8 と読まれるように）
    /// - 改行は CRLF、区切りは <c> , </c>（セッティング PC と同じ）
    /// - 1 行目は 64ch 形式の説明行（列の役割から作る）。読み戻すときの列の役割は session.json を正とする
    /// - 数値は <c>G17</c>（丸めない）、HEX は 8 桁の大文字、TIM は <c>yyyy/MM/dd HH:mm:ss</c>
    /// </summary>
    public static class DataCsvWriter
    {
        private const string Separator = " , ";
        private const string NewLine = "\r\n";

        /// <summary>
        /// <paramref name="dataset"/> を <paramref name="output"/> に書く。ストリームは閉じない。
        /// 説明行の項目名は <paramref name="languageTag"/>（"ja" で始まれば日本語、ほかは英語。ADR-012）。
        /// </summary>
        public static void Write(Dataset dataset, Stream output, string languageTag)
        {
            if (dataset == null)
            {
                throw new ArgumentNullException(nameof(dataset));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            using var writer = new StreamWriter(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), 1 << 16, leaveOpen: true)
            {
                NewLine = NewLine,
            };

            var columns = dataset.Columns;
            var sb = new StringBuilder();
            for (int c = 0; c < columns.Count; c++)
            {
                if (c > 0)
                {
                    sb.Append(Separator);
                }

                sb.Append(HeaderOf(columns[c], c, languageTag ?? string.Empty));
            }

            writer.Write(sb.ToString());
            writer.Write(NewLine);

            for (int row = 0; row < dataset.PointCount; row++)
            {
                sb.Clear();
                for (int c = 0; c < columns.Count; c++)
                {
                    if (c > 0)
                    {
                        sb.Append(Separator);
                    }

                    sb.Append(ValueOf(columns[c], row));
                }

                writer.Write(sb.ToString());
                writer.Write(NewLine);
            }

            writer.Flush();
        }

        /// <summary>64ch 形式の説明行の 1 列分: <c>CHnn:項目名(型) [TASKn;AXm]</c>。</summary>
        internal static string HeaderOf(Column column, int position, string languageTag)
        {
            string number = (position + 1).ToString("00", CultureInfo.InvariantCulture);
            string item = ItemNameTable.NameOf(column.Role.Item, languageTag)
                ?? column.Role.UnknownItemName
                ?? "Column" + (position + 1).ToString(CultureInfo.InvariantCulture);
            string header = "CH" + number + ":" + Sanitize(item) + "(" + KindName(column.ValueKind) + ")";
            if (column.Role.Task.HasValue && column.Role.Axis.HasValue)
            {
                header += string.Format(CultureInfo.InvariantCulture, " [TASK{0};AX{1}]", column.Role.Task.Value, column.Role.Axis.Value);
            }

            return header;
        }

        /// <summary>
        /// 説明行の形を崩す文字（区切り、括弧、改行）を <c>_</c> にする。項目名は session.json から戻すので、ここで変えても失われない。
        /// 空になったら「Column」にする（64ch 形式は項目名が空だと見分けられない）。
        /// </summary>
        private static string Sanitize(string name)
        {
            var sb = new StringBuilder(name.Length);
            foreach (char ch in name.Trim())
            {
                switch (ch)
                {
                    case ',':
                    case '(':
                    case ')':
                    case '[':
                    case ']':
                    case '\r':
                    case '\n':
                        sb.Append('_');
                        break;
                    default:
                        sb.Append(ch);
                        break;
                }
            }

            return sb.Length == 0 ? "Column" : sb.ToString();
        }

        private static string KindName(ValueKind kind) => kind switch
        {
            ValueKind.Hex => "HEX",
            ValueKind.Time => "TIM",
            _ => "DEC",
        };

        private static string ValueOf(Column column, int row) => column.ValueKind switch
        {
            ValueKind.Hex => column.HexValues![row].ToString("X8", CultureInfo.InvariantCulture),
            ValueKind.Time => column.Times![row].ToString(CsvImporter.TimeFormat, CultureInfo.InvariantCulture),
            _ => column.Decimals![row].ToString("G17", CultureInfo.InvariantCulture),
        };
    }
}
