namespace TpcVisualLogging.Data
{
    /// <summary>列の値の型（説明行の CSV Out Type。contracts/data-csv.md「値の型」）。</summary>
    public enum ValueKind
    {
        /// <summary>10 進の数（DEC）。位置など。</summary>
        Decimal,

        /// <summary>16 進（HEX）。軸ステータスなど。</summary>
        Hex,

        /// <summary>日時（TIM）。1 秒単位の時計。</summary>
        Time,
    }

    /// <summary>読み込んだ CSV の形（data-model §1）。</summary>
    public enum SourceFormat
    {
        /// <summary>TPC-Excel 形式（2 列。説明行はあってもなくてもよい）。</summary>
        TwoColumn,

        /// <summary>セッティング PC の 64ch 形式（`CHnn:項目(型) [TASKn;AXm]`）。</summary>
        Ch64,

        /// <summary>セッティング PC の 2ch 形式（`項目[TASKn_AXm]`）。</summary>
        Ch2,

        /// <summary>説明行のない 3 列以上、またはどの形にも当たらない多列。</summary>
        NoHeaderMultiColumn,
    }

    /// <summary>列の項目（data-model §1 の ColumnRole.Item）。</summary>
    public enum ItemKind
    {
        CommandPosition,
        MachinePosition,
        VirtualCommandPosition,
        AxisStatus,
        Clock,
        Unknown,
    }
}
