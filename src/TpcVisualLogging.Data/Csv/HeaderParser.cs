using System;
using System.Collections.Generic;
using System.Globalization;

namespace TpcVisualLogging.Data.Csv
{
    /// <summary>説明行の 1 つの値（1 列）を分解した結果。</summary>
    public sealed class ParsedColumnHeader
    {
        public ParsedColumnHeader(string? text, SourceFormat? format, ColumnRole role, ValueKind valueKind)
        {
            Text = text;
            Format = format;
            Role = role;
            ValueKind = valueKind;
        }

        /// <summary>説明行の文字（前後の空白を取ったもの）。説明行がなければ null。</summary>
        public string? Text { get; }

        /// <summary>当たった形（<see cref="SourceFormat.Ch64"/> か <see cref="SourceFormat.Ch2"/>）。どれにも当たらなければ null。</summary>
        public SourceFormat? Format { get; }

        public ColumnRole Role { get; }

        public ValueKind ValueKind { get; }
    }

    /// <summary>説明行を分解した結果（列ごとの役割と型、ファイルの形）。</summary>
    public sealed class ParsedHeader
    {
        public ParsedHeader(SourceFormat format, IReadOnlyList<ParsedColumnHeader> columns)
        {
            Format = format;
            Columns = columns;
        }

        public SourceFormat Format { get; }

        public IReadOnlyList<ParsedColumnHeader> Columns { get; }
    }

    /// <summary>
    /// 説明行の分解（T072。contracts/data-csv.md「説明行の形と、列の見分け方」、FR-003〜FR-006）。
    /// 64ch 形式 <c>CHnn:項目(型) [TASKn;AXm]</c> と 2ch 形式 <c>項目[TASKn_AXm]</c> を、列ごとに見分ける。
    /// 列の並び順では見分けない。項目は <see cref="ItemNameTable"/> で当てる。正規表現を使わない（research R7）。
    /// </summary>
    public static class HeaderParser
    {
        /// <summary>
        /// 説明行の値の並びを分解する。<paramref name="fields"/> が null なら説明行なし（役割は Unknown、型は Decimal）。
        /// <paramref name="columnCount"/> はデータの列の数（説明行の値の数と違うこともあるので、こちらに合わせる）。
        /// </summary>
        public static ParsedHeader Parse(IReadOnlyList<string>? fields, int columnCount)
        {
            var columns = new ParsedColumnHeader[columnCount];
            bool anyCh64 = false;
            bool anyCh2 = false;
            for (int c = 0; c < columnCount; c++)
            {
                string? text = fields != null && c < fields.Count ? fields[c].Trim() : null;
                var parsed = ParseColumn(text);
                columns[c] = parsed;
                anyCh64 |= parsed.Format == SourceFormat.Ch64;
                anyCh2 |= parsed.Format == SourceFormat.Ch2;
            }

            SourceFormat format;
            if (anyCh64)
            {
                format = SourceFormat.Ch64;
            }
            else if (anyCh2)
            {
                format = SourceFormat.Ch2;
            }
            else
            {
                format = columnCount == 2 ? SourceFormat.TwoColumn : SourceFormat.NoHeaderMultiColumn;
            }

            return new ParsedHeader(format, columns);
        }

        /// <summary>説明行の 1 つの値を分解する。どの形にも当たらなければ、役割は「不明な項目」（元の文字を名前にする）。</summary>
        public static ParsedColumnHeader ParseColumn(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return new ParsedColumnHeader(null, null, ColumnRole.Unknown(), ValueKind.Decimal);
            }

            string t = text!.Trim();
            return TryParseCh64(t) ?? TryParseCh2(t) ?? new ParsedColumnHeader(t, null, ColumnRole.Unknown(t), ValueKind.Decimal);
        }

        /// <summary>64ch 形式: <c>CHnn:項目(型) [TASKn;AXm]</c>。時計は <c>[...]</c> がない。</summary>
        private static ParsedColumnHeader? TryParseCh64(string t)
        {
            if (t.Length < 4 || !t.StartsWith("CH", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            int colon = t.IndexOf(':');
            if (colon <= 2 || !IsDigits(t, 2, colon - 2))
            {
                return null;
            }

            int open = t.IndexOf('(', colon + 1);
            int close = open < 0 ? -1 : t.IndexOf(')', open + 1);
            if (open < 0 || close < 0)
            {
                return null;
            }

            string itemName = t.Substring(colon + 1, open - colon - 1).Trim();
            string typeName = t.Substring(open + 1, close - open - 1).Trim();
            if (itemName.Length == 0 || !TryParseValueKind(typeName, out var kind))
            {
                return null;
            }

            string rest = t.Substring(close + 1).Trim();
            int? task = null;
            int? axis = null;
            if (rest.Length > 0)
            {
                // [TASKn;AXm]
                if (!TryParseTaskAxis(rest, ';', out task, out axis))
                {
                    return null;
                }
            }

            return new ParsedColumnHeader(t, SourceFormat.Ch64, MakeRole(itemName, task, axis), kind);
        }

        /// <summary>2ch 形式: <c>項目[TASKn_AXm]</c>（項目と <c>[</c> の間に空白がない）。値は 10 進。</summary>
        private static ParsedColumnHeader? TryParseCh2(string t)
        {
            int open = t.LastIndexOf('[');
            if (open <= 0 || char.IsWhiteSpace(t[open - 1]))
            {
                return null;
            }

            if (!TryParseTaskAxis(t.Substring(open), '_', out var task, out var axis))
            {
                return null;
            }

            string itemName = t.Substring(0, open);
            return new ParsedColumnHeader(t, SourceFormat.Ch2, MakeRole(itemName, task, axis), ValueKind.Decimal);
        }

        /// <summary><c>[TASKn{sep}AXm]</c> を読む。</summary>
        private static bool TryParseTaskAxis(string s, char separator, out int? task, out int? axis)
        {
            task = null;
            axis = null;
            if (s.Length < 2 || s[0] != '[' || s[s.Length - 1] != ']')
            {
                return false;
            }

            string inner = s.Substring(1, s.Length - 2);
            int sep = inner.IndexOf(separator);
            if (sep < 0)
            {
                return false;
            }

            if (!TryParsePrefixedNumber(inner.Substring(0, sep).Trim(), "TASK", out int t) ||
                !TryParsePrefixedNumber(inner.Substring(sep + 1).Trim(), "AX", out int a))
            {
                return false;
            }

            task = t;
            axis = a;
            return true;
        }

        private static bool TryParsePrefixedNumber(string s, string prefix, out int value)
        {
            value = 0;
            return s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                IsDigits(s, prefix.Length, s.Length - prefix.Length) &&
                int.TryParse(s.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryParseValueKind(string s, out ValueKind kind)
        {
            switch (s.ToUpperInvariant())
            {
                case "DEC":
                    kind = ValueKind.Decimal;
                    return true;
                case "HEX":
                    kind = ValueKind.Hex;
                    return true;
                case "TIM":
                    kind = ValueKind.Time;
                    return true;
                default:
                    kind = ValueKind.Decimal;
                    return false;
            }
        }

        private static ColumnRole MakeRole(string itemName, int? task, int? axis)
        {
            var item = ItemNameTable.Find(itemName);
            return new ColumnRole(item, task, axis, item == ItemKind.Unknown ? itemName.Trim() : null);
        }

        private static bool IsDigits(string s, int start, int length)
        {
            if (length <= 0)
            {
                return false;
            }

            for (int i = start; i < start + length; i++)
            {
                if (s[i] < '0' || s[i] > '9')
                {
                    return false;
                }
            }

            return true;
        }
    }
}
