using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using TpcVisualLogging.Data;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>
    /// 列の役割の画面（T075。FR-006、FR-046。MVP の確認 #12〜#14）。
    /// 別の画面に、データの列を表の形（1 列 1 行）で並べる。直した値は下書きで持ち、「OK」（<see cref="Apply"/>）のときだけデータに反映する。
    /// 「キャンセル」なら何も変えない（直している途中で、解析に使う列の選択が動かない。#11）。
    /// </summary>
    public sealed class ColumnRolesViewModel : ObservableObject
    {
        private readonly Action<IReadOnlyList<(int Index, ColumnRole Role)>> _apply;

        /// <param name="dataset">データ。</param>
        /// <param name="usedAs">列の番号ごとの、解析に使う列の枠の名前（例: 2 → "X"）。</param>
        /// <param name="usageText">この解析がどの役割の列を使うかの説明。</param>
        /// <param name="apply">「OK」で、直した列の役割を渡す先。</param>
        public ColumnRolesViewModel(Dataset dataset, IReadOnlyDictionary<int, string> usedAs, string usageText,
            Action<IReadOnlyList<(int Index, ColumnRole Role)>> apply)
        {
            if (dataset == null)
            {
                throw new ArgumentNullException(nameof(dataset));
            }

            _apply = apply ?? throw new ArgumentNullException(nameof(apply));
            UsageText = usageText ?? string.Empty;
            FileName = dataset.SourceFileName;
            Rows = dataset.Columns
                .Select(c => new ColumnRoleRowViewModel(c, usedAs != null && usedAs.TryGetValue(c.Index, out var slot) ? slot : null))
                .ToList();
            foreach (var row in Rows)
            {
                row.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(ColumnRoleRowViewModel.HasInputError))
                    {
                        OnPropertyChanged(nameof(HasInputError));
                    }
                };
            }
        }

        public IReadOnlyList<ColumnRoleRowViewModel> Rows { get; }

        /// <summary>データのファイル名（画面の見出し）。</summary>
        public string FileName { get; }

        /// <summary>この解析がどの役割の列を使うかの説明（#14）。</summary>
        public string UsageText { get; }

        /// <summary>どれかの行のタスクか軸の入力欄が、0 以上の整数でも空でもない。</summary>
        public bool HasInputError => Rows.Any(r => r.HasInputError);

        /// <summary>
        /// 「OK」。直した行の役割をデータに反映する。入力欄に誤りがあれば何もせず false を返す（画面は閉じない）。
        /// </summary>
        public bool Apply()
        {
            if (HasInputError)
            {
                return false;
            }

            var changes = Rows.Where(r => r.IsChanged).Select(r => (r.Index, r.DraftRole)).ToList();
            if (changes.Count > 0)
            {
                _apply(changes);
            }

            return true;
        }
    }

    /// <summary>項目の選択肢の 1 つ。</summary>
    public sealed class ItemOption
    {
        public ItemOption(ItemKind item)
        {
            Item = item;
        }

        public ItemKind Item { get; }

        public string Label => ColumnRoleText.ItemName(Item, null);

        public override string ToString() => Label;
    }

    /// <summary>列の役割の画面の 1 行（下書き）。</summary>
    public sealed class ColumnRoleRowViewModel : ObservableObject
    {
        private readonly Column _column;
        private ItemKind _item;
        private string _taskText;
        private string _axisText;
        private bool _hasInputError;

        public ColumnRoleRowViewModel(Column column, string? usedAsSlot)
        {
            _column = column ?? throw new ArgumentNullException(nameof(column));
            _item = column.Role.Item;
            _taskText = FormatInt(column.Role.Task);
            _axisText = FormatInt(column.Role.Axis);
            UsedAs = usedAsSlot == null ? string.Empty : Text.Format("ColumnRoles_UsedAs", SlotLabel(usedAsSlot));
            ItemOptions = OptionsFor(column.ValueKind, column.Role.Item);
        }

        /// <summary>0 始まりの列の番号（AutomationId に使う）。</summary>
        public int Index => _column.Index;

        /// <summary>1 始まりの列の番号（画面に出す）。</summary>
        public int Number => _column.Index + 1;

        /// <summary>列の名前（説明行の文字はそのまま。なければ「列 n」）。</summary>
        public string Name => ColumnRoleText.ColumnName(_column);

        /// <summary>値の型の名前（10 進、16 進、日時）。</summary>
        public string ValueKindText => Text.Get("ValueKind_" + _column.ValueKind);

        /// <summary>項目の選択肢。値の型に合うものだけ（10 進は位置、16 進は軸ステータス、日時は時計。どれも「不明な項目」を含む。#14）。</summary>
        public IReadOnlyList<ItemOption> ItemOptions { get; }

        /// <summary>今、解析に使う列として選ばれていれば「X に使用」など。選ばれていなければ空（#14）。</summary>
        public string UsedAs { get; }

        public bool IsUsed => UsedAs.Length > 0;

        /// <summary>役割の項目（下書き）。</summary>
        public ItemKind Item
        {
            get => _item;
            set
            {
                if (SetProperty(ref _item, value))
                {
                    OnDraftChanged();
                }
            }
        }

        /// <summary>タスクの番号の入力欄（空なら番号なし。下書き）。</summary>
        public string TaskText
        {
            get => _taskText;
            set
            {
                if (SetProperty(ref _taskText, value ?? string.Empty))
                {
                    OnDraftChanged();
                }
            }
        }

        /// <summary>軸の番号の入力欄（空なら番号なし。下書き）。</summary>
        public string AxisText
        {
            get => _axisText;
            set
            {
                if (SetProperty(ref _axisText, value ?? string.Empty))
                {
                    OnDraftChanged();
                }
            }
        }

        /// <summary>タスクか軸の入力欄が、0 以上の整数でも空でもない。</summary>
        public bool HasInputError
        {
            get => _hasInputError;
            private set => SetProperty(ref _hasInputError, value);
        }

        /// <summary>下書きが今の役割と違うか（この画面で直した行。色を変える）。</summary>
        public bool IsChanged => !HasInputError && !DraftRole.Equals(_column.Role);

        /// <summary>前に利用者が役割を直した列か。</summary>
        public bool RoleEditedByUser => _column.RoleEditedByUser;

        /// <summary>「不明な項目」か（目立たせる）。</summary>
        public bool IsUnknown => _item == ItemKind.Unknown;

        /// <summary>下書きの役割。「不明な項目」のままなら元の項目名を残す。</summary>
        internal ColumnRole DraftRole
        {
            get
            {
                TryParse(_taskText, out var task);
                TryParse(_axisText, out var axis);
                return new ColumnRole(_item, task, axis, _item == ItemKind.Unknown ? _column.Role.UnknownItemName : null);
            }
        }

        private void OnDraftChanged()
        {
            HasInputError = !TryParse(_taskText, out _) || !TryParse(_axisText, out _);
            OnPropertyChanged(nameof(IsChanged));
            OnPropertyChanged(nameof(IsUnknown));
        }

        private static IReadOnlyList<ItemOption> OptionsFor(ValueKind kind, ItemKind current)
        {
            ItemKind[] items = kind switch
            {
                ValueKind.Hex => new[] { ItemKind.AxisStatus, ItemKind.Unknown },
                ValueKind.Time => new[] { ItemKind.Clock, ItemKind.Unknown },
                _ => new[] { ItemKind.CommandPosition, ItemKind.MachinePosition, ItemKind.VirtualCommandPosition, ItemKind.Unknown },
            };

            // 説明行で型に合わない項目が付いていた列も、今の項目は選べるようにしておく
            if (!items.Contains(current))
            {
                items = new[] { current }.Concat(items).ToArray();
            }

            return items.Select(i => new ItemOption(i)).ToList();
        }

        private static string SlotLabel(string slot)
        {
            string key = "Slot_" + slot;
            string text = Text.Get(key);
            return text == key ? slot : text;
        }

        /// <summary>空は null（番号なし）として読める。0 以上の整数も読める。</summary>
        private static bool TryParse(string text, out int? value)
        {
            value = null;
            string t = (text ?? string.Empty).Trim();
            if (t.Length == 0)
            {
                return true;
            }

            if (int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out int v))
            {
                value = v;
                return true;
            }

            return false;
        }

        private static string FormatInt(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>列と役割の画面の文字（列の選択と列の役割の画面で共通）。</summary>
    public static class ColumnRoleText
    {
        /// <summary>列の名前（説明行の文字はそのまま。訳さない。FR-046）。説明行がなければ「列 n」。</summary>
        public static string ColumnName(Column column) =>
            column.HeaderText ?? Text.Format("Column_Unnamed", column.Index + 1);

        /// <summary>項目の名前（画面の言語。対応表の名前を使う）。「不明な項目」は元の名前を添える。</summary>
        public static string ItemName(ItemKind item, string? unknownName)
        {
            if (item == ItemKind.Unknown)
            {
                return string.IsNullOrEmpty(unknownName) ? Text.Get("Item_Unknown") : Text.Format("Item_UnknownNamed", unknownName!);
            }

            return ItemNameTable.NameOf(item, CultureInfo.CurrentUICulture.Name) ?? item.ToString();
        }

        /// <summary>役割の短い説明（例: 「機械位置 · TASK0 · AX1」）。</summary>
        public static string Describe(ColumnRole role)
        {
            var parts = new List<string> { ItemName(role.Item, role.UnknownItemName) };
            if (role.Task.HasValue)
            {
                parts.Add("TASK" + role.Task.Value.ToString(CultureInfo.InvariantCulture));
            }

            if (role.Axis.HasValue)
            {
                parts.Add("AX" + role.Axis.Value.ToString(CultureInfo.InvariantCulture));
            }

            return string.Join(" · ", parts);
        }

        /// <summary>
        /// 解析に使う列の選択肢に出す名前。列の名前に、説明行から分からない役割（説明行がない列、利用者が直した役割）を添える。
        /// </summary>
        public static string OptionLabel(Column column)
        {
            string name = ColumnName(column);
            bool addRole = column.Role.Item != ItemKind.Unknown && (column.HeaderText == null || column.RoleEditedByUser);
            return addRole ? name + " (" + Describe(column.Role) + ")" : name;
        }
    }
}
