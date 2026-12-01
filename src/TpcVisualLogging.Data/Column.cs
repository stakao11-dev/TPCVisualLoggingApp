using System;

namespace TpcVisualLogging.Data
{
    /// <summary>データの中の 1 列（data-model §1）。値は変えない。役割だけは利用者が直せる（FR-006）。</summary>
    public sealed class Column
    {
        private Column(int index, string? headerText, ValueKind valueKind, ColumnRole role,
            double[]? decimals, uint[]? hexValues, DateTime[]? times)
        {
            Index = index;
            HeaderText = headerText;
            ValueKind = valueKind;
            Role = role;
            Decimals = decimals;
            HexValues = hexValues;
            Times = times;
        }

        public static Column FromDecimals(int index, string? headerText, ColumnRole role, double[] values) =>
            new Column(index, headerText, ValueKind.Decimal, role, values ?? throw new ArgumentNullException(nameof(values)), null, null);

        public static Column FromHex(int index, string? headerText, ColumnRole role, uint[] values) =>
            new Column(index, headerText, ValueKind.Hex, role, null, values ?? throw new ArgumentNullException(nameof(values)), null);

        public static Column FromTimes(int index, string? headerText, ColumnRole role, DateTime[] values) =>
            new Column(index, headerText, ValueKind.Time, role, null, null, values ?? throw new ArgumentNullException(nameof(values)));

        /// <summary>0 始まりの列の番号。</summary>
        public int Index { get; }

        /// <summary>この列の説明行の文字（訳さない。FR-046）。説明行がなければ null。</summary>
        public string? HeaderText { get; }

        public ValueKind ValueKind { get; }

        public ColumnRole Role { get; private set; }

        /// <summary>利用者が役割を直したか。</summary>
        public bool RoleEditedByUser { get; private set; }

        /// <summary>ValueKind が Decimal のときの値。</summary>
        public double[]? Decimals { get; }

        /// <summary>ValueKind が Hex のときの値。</summary>
        public uint[]? HexValues { get; }

        /// <summary>ValueKind が Time のときの値。</summary>
        public DateTime[]? Times { get; }

        public int Count => Decimals?.Length ?? HexValues?.Length ?? Times?.Length ?? 0;

        /// <summary>役割を変える。<paramref name="byUser"/> が true なら、利用者が直した印を付ける。</summary>
        public void SetRole(ColumnRole role, bool byUser)
        {
            Role = role ?? throw new ArgumentNullException(nameof(role));
            if (byUser)
            {
                RoleEditedByUser = true;
            }
        }

        /// <summary>状態のファイルから戻すときに、利用者が直した印をそのまま戻す。</summary>
        public void RestoreRole(ColumnRole role, bool editedByUser)
        {
            Role = role ?? throw new ArgumentNullException(nameof(role));
            RoleEditedByUser = editedByUser;
        }
    }
}
