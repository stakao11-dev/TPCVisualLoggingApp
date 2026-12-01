using System;
using System.Collections.Generic;
using System.Linq;

namespace TpcVisualLogging.Data
{
    /// <summary>
    /// 読み込んだ 1 つのデータ（data-model §1）。値の欠けたファイルは読み込まないので、データには欠けがない（FR-009）。
    /// </summary>
    public sealed class Dataset
    {
        public Dataset(Guid id, string sourceFileName, SourceFormat sourceFormat,
            IReadOnlyList<string> headerLines, IReadOnlyList<Column> columns)
        {
            if (columns == null || columns.Count == 0)
            {
                throw new ArgumentException("列が 1 つもない。", nameof(columns));
            }

            int count = columns[0].Count;
            if (columns.Any(c => c.Count != count))
            {
                throw new ArgumentException("列ごとに点の数が違う。", nameof(columns));
            }

            Id = id;
            SourceFileName = sourceFileName ?? throw new ArgumentNullException(nameof(sourceFileName));
            DisplayName = sourceFileName;
            SourceFormat = sourceFormat;
            HeaderLines = headerLines ?? Array.Empty<string>();
            Columns = columns;
            PointCount = count;
        }

        public Guid Id { get; }

        /// <summary>一覧に出す名前。同じ名前があれば一覧の側で ` (2)` などを添える。</summary>
        public string DisplayName { get; set; }

        /// <summary>元のファイル名（パスを除く）。グラフのタイトルと比べるときの見出しに使う（FR-016、FR-034）。</summary>
        public string SourceFileName { get; }

        public SourceFormat SourceFormat { get; }

        /// <summary>取り除いた説明行（そのまま。訳さない）。</summary>
        public IReadOnlyList<string> HeaderLines { get; }

        public IReadOnlyList<Column> Columns { get; }

        /// <summary>点の数（すべての列で同じ）。</summary>
        public int PointCount { get; }
    }
}
