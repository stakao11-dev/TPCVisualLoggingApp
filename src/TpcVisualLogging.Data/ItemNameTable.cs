using System;
using System.Collections.Generic;

namespace TpcVisualLogging.Data
{
    /// <summary>
    /// 説明行の項目名と <see cref="ItemKind"/> の対応表（contracts/data-csv.md「項目名の対応表」、FR-004）。
    /// 新しい項目名が分かったら、ここに足す。大文字・小文字を区別せず、前後の空白を取って引く。
    /// </summary>
    public static class ItemNameTable
    {
        private static readonly (ItemKind Item, string Japanese, string English)[] Entries =
        {
            (ItemKind.CommandPosition, "指令位置", "Command position"),
            (ItemKind.MachinePosition, "機械位置", "Machine position"),
            (ItemKind.VirtualCommandPosition, "仮想指令位置", "Virtual Command Position"),
            (ItemKind.AxisStatus, "軸ステータス", "Axis Status"),
            (ItemKind.Clock, "時計", "Time"),
        };

        private static readonly Dictionary<string, ItemKind> Lookup = BuildLookup();

        private static Dictionary<string, ItemKind> BuildLookup()
        {
            var d = new Dictionary<string, ItemKind>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Entries)
            {
                d[e.Japanese] = e.Item;
                d[e.English] = e.Item;
            }

            return d;
        }

        /// <summary>項目名から Item を引く。対応表になければ Unknown。</summary>
        public static ItemKind Find(string? name)
        {
            if (name == null)
            {
                return ItemKind.Unknown;
            }

            return Lookup.TryGetValue(name.Trim(), out var item) ? item : ItemKind.Unknown;
        }

        /// <summary>Item の名前を、言語（"ja" で始まれば日本語、ほかは英語）で返す。Unknown は null。</summary>
        public static string? NameOf(ItemKind item, string languageTag)
        {
            bool japanese = languageTag != null && languageTag.StartsWith("ja", StringComparison.OrdinalIgnoreCase);
            foreach (var e in Entries)
            {
                if (e.Item == item)
                {
                    return japanese ? e.Japanese : e.English;
                }
            }

            return null;
        }
    }
}
