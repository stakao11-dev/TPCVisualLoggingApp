using System;

namespace TpcVisualLogging.Data
{
    /// <summary>
    /// 列の役割（どのタスクの、どの軸の、どの項目か）。data-model §1。
    /// 値は変えない。役割を直すときは新しい ColumnRole を作って <see cref="Column.SetRole"/> に渡す。
    /// </summary>
    public sealed class ColumnRole : IEquatable<ColumnRole>
    {
        public ColumnRole(ItemKind item, int? task, int? axis, string? unknownItemName = null)
        {
            Item = item;
            Task = task;
            Axis = axis;
            UnknownItemName = item == ItemKind.Unknown ? unknownItemName : null;
        }

        /// <summary>役割の分からない列（説明行がない、対応表にない項目名）。</summary>
        public static ColumnRole Unknown(string? itemName = null) => new ColumnRole(ItemKind.Unknown, null, null, itemName);

        public ItemKind Item { get; }

        /// <summary>タスクの番号（`TASKn` の n）。</summary>
        public int? Task { get; }

        /// <summary>論理軸の番号（`AXm` の m）。</summary>
        public int? Axis { get; }

        /// <summary>Item が Unknown のときの元の項目名。</summary>
        public string? UnknownItemName { get; }

        /// <summary>解析に使える位置の項目か（指令位置、機械位置、仮想指令位置）。</summary>
        public bool IsPosition =>
            Item == ItemKind.CommandPosition || Item == ItemKind.MachinePosition || Item == ItemKind.VirtualCommandPosition;

        public bool Equals(ColumnRole? other) =>
            other is not null && Item == other.Item && Task == other.Task && Axis == other.Axis &&
            string.Equals(UnknownItemName, other.UnknownItemName, StringComparison.Ordinal);

        public override bool Equals(object? obj) => Equals(obj as ColumnRole);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = (int)Item;
                h = (h * 397) ^ (Task ?? -1);
                h = (h * 397) ^ (Axis ?? -1);
                h = (h * 397) ^ (UnknownItemName?.GetHashCode() ?? 0);
                return h;
            }
        }

        public override string ToString() => $"{Item} TASK{Task?.ToString() ?? "-"} AX{Axis?.ToString() ?? "-"}";
    }
}
