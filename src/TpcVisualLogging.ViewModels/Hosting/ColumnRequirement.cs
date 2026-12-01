using System;
using System.Collections.Generic;
using System.Linq;
using TpcVisualLogging.Data;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>
    /// 解析に使う列の決まり（T074。data-model §2「解析に使う列」、FR-015）。
    /// 枠（Slots）の名前と、データから既定の列を選ぶ規則を持つ。
    /// </summary>
    public sealed class ColumnRequirement
    {
        public ColumnRequirement(IReadOnlyList<string> slots, Func<Dataset, IReadOnlyList<int?>>? selectDefault = null, string? usageKey = null)
        {
            if (slots == null || slots.Count == 0)
            {
                throw new ArgumentException("枠が 1 つもない。", nameof(slots));
            }

            Slots = slots;
            SelectDefault = selectDefault ?? (d => FirstColumns(d, slots.Count));
            UsageKey = usageKey;
        }

        /// <summary>この解析がどの役割の列を使うかの説明の Localization のキー（列の役割の画面に出す。MVP の確認 #14）。</summary>
        public string? UsageKey { get; }

        /// <summary>枠の名前（例: "X"、"Y"、"Series1"）。AutomationId の Analysis.Columns.&lt;名前&gt; にも使う。</summary>
        public IReadOnlyList<string> Slots { get; }

        /// <summary>データから既定の列を選ぶ。選べない枠は null。</summary>
        public Func<Dataset, IReadOnlyList<int?>> SelectDefault { get; }

        /// <summary>
        /// 真円精度・直線精度の規則: X 軸と Y 軸の機械位置（軸の番号が小さい 2 つの軸）。
        /// 列の役割が 1 つも分からないデータ（説明行がない、どの形にも当たらない）は、TPC-Excel と同じく 1 列目と 2 列目。
        /// 役割は分かるが機械位置が 2 軸そろわなければ、選ばない（利用者に選ばせる）。
        /// </summary>
        public static IReadOnlyList<int?> MachinePositionPair(Dataset dataset)
        {
            if (!HasKnownRoles(dataset))
            {
                return FirstColumns(dataset, 2);
            }

            var machines = PositionColumns(dataset, ItemKind.MachinePosition)
                .GroupBy(c => (c.Role.Task ?? int.MaxValue, c.Role.Axis ?? int.MaxValue))
                .OrderBy(g => g.Key.Item1).ThenBy(g => g.Key.Item2)
                .Select(g => g.First().Index)
                .Take(2)
                .ToList();

            return machines.Count == 2 ? new int?[] { machines[0], machines[1] } : new int?[2];
        }

        /// <summary>
        /// サーボ応答精度の規則: 同じ軸の指令位置と機械位置（軸の番号が小さいほうの軸）。
        /// 列の役割が 1 つも分からないデータは、1 列目と 2 列目。同じ軸の 2 つがそろわなければ、選ばない。
        /// </summary>
        public static IReadOnlyList<int?> CommandAndMachineOfSameAxis(Dataset dataset)
        {
            if (!HasKnownRoles(dataset))
            {
                return FirstColumns(dataset, 2);
            }

            var commands = PositionColumns(dataset, ItemKind.CommandPosition).ToList();
            var machines = PositionColumns(dataset, ItemKind.MachinePosition).ToList();
            foreach (var cmd in commands
                .OrderBy(c => c.Role.Task ?? int.MaxValue)
                .ThenBy(c => c.Role.Axis ?? int.MaxValue))
            {
                if (cmd.Role.Axis == null)
                {
                    continue;
                }

                var machine = machines.FirstOrDefault(m => m.Role.Task == cmd.Role.Task && m.Role.Axis == cmd.Role.Axis);
                if (machine != null)
                {
                    return new int?[] { cmd.Index, machine.Index };
                }
            }

            return new int?[2];
        }

        /// <summary>先頭から順に、Decimal の列を選ぶ（説明行のない CSV の既定。TPC-Excel は先頭の 2 列を使う）。</summary>
        public static IReadOnlyList<int?> FirstColumns(Dataset dataset, int count)
        {
            var result = new int?[count];
            int slot = 0;
            foreach (var c in dataset.Columns)
            {
                if (slot >= count)
                {
                    break;
                }

                if (c.ValueKind == ValueKind.Decimal)
                {
                    result[slot++] = c.Index;
                }
            }

            return result;
        }

        /// <summary>役割の分かる列（Unknown でない）が 1 つでもあるか。</summary>
        private static bool HasKnownRoles(Dataset dataset) => dataset.Columns.Any(c => c.Role.Item != ItemKind.Unknown);

        private static IEnumerable<Column> PositionColumns(Dataset dataset, ItemKind item) =>
            dataset.Columns.Where(c => c.ValueKind == ValueKind.Decimal && c.Role.Item == item);
    }
}
