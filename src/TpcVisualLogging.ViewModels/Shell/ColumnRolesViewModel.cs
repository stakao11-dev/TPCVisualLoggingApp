using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using TpcVisualLogging.Data;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>
    /// 解析のタブのデータの列の一覧と、列の役割の表示・手直し（T075。FR-006、FR-046、ADR-016）。
    /// 説明行の文字はそのまま出す。役割（項目、タスク、軸）は利用者が直せ、直した列には <see cref="Column.RoleEditedByUser"/> の印が付く。
    /// </summary>
    public sealed class ColumnRolesViewModel : ObservableObject
    {
        public ColumnRolesViewModel(Dataset dataset, Action? rolesChanged = null)
        {
            if (dataset == null)
            {
                throw new ArgumentNullException(nameof(dataset));
            }

            Rows = dataset.Columns.Select(c => new ColumnRoleRowViewModel(c, rolesChanged)).ToList();
        }

        public IReadOnlyList<ColumnRoleRowViewModel> Rows { get; }

        /// <summary>役割の項目の選択肢（どの列にも同じ）。</summary>
        public static IReadOnlyList<ItemOption> ItemOptions { get; } =
            ((ItemKind[])Enum.GetValues(typeof(ItemKind))).Select(k => new ItemOption(k)).ToList();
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

    /// <summary>列の役割の 1 行。</summary>
    public sealed class ColumnRoleRowViewModel : ObservableObject
    {
        private readonly Column _column;
        private readonly Action? _rolesChanged;
        private string _taskText;
        private string _axisText;
        private bool _hasInputError;

        public ColumnRoleRowViewModel(Column column, Action? rolesChanged)
        {
            _column = column ?? throw new ArgumentNullException(nameof(column));
            _rolesChanged = rolesChanged;
            _taskText = FormatInt(column.Role.Task);
            _axisText = FormatInt(column.Role.Axis);
        }

        /// <summary>0 始まりの列の番号（AutomationId に使う）。</summary>
        public int Index => _column.Index;

        /// <summary>列の名前（説明行の文字はそのまま。なければ「列 n」）。</summary>
        public string Name => ColumnRoleText.ColumnName(_column);

        /// <summary>値の型の名前（10 進、16 進、日時）。</summary>
        public string ValueKindText => Text.Get("ValueKind_" + _column.ValueKind);

        public IReadOnlyList<ItemOption> ItemOptions => ColumnRolesViewModel.ItemOptions;

        /// <summary>役割の項目。変えると、利用者が直した印が付く。</summary>
        public ItemKind Item
        {
            get => _column.Role.Item;
            set
            {
                if (value == _column.Role.Item)
                {
                    return;
                }

                Apply(value, ParseOrKeep(_taskText, _column.Role.Task), ParseOrKeep(_axisText, _column.Role.Axis));
            }
        }

        /// <summary>タスクの番号の入力欄（空なら番号なし）。</summary>
        public string TaskText
        {
            get => _taskText;
            set => SetNumber(ref _taskText, value, axis: false);
        }

        /// <summary>軸の番号の入力欄（空なら番号なし）。</summary>
        public string AxisText
        {
            get => _axisText;
            set => SetNumber(ref _axisText, value, axis: true);
        }

        /// <summary>タスクか軸の入力欄が、0 以上の整数でも空でもない。</summary>
        public bool HasInputError
        {
            get => _hasInputError;
            private set => SetProperty(ref _hasInputError, value);
        }

        /// <summary>役割の短い説明（例: 「機械位置 · TASK0 · AX1」、「不明な項目（X）」）。</summary>
        public string RoleText => ColumnRoleText.Describe(_column.Role);

        /// <summary>利用者が役割を直したか。</summary>
        public bool RoleEditedByUser => _column.RoleEditedByUser;

        /// <summary>役割が分からない列か（「不明な項目」。目立たせる）。</summary>
        public bool IsUnknown => _column.Role.Item == ItemKind.Unknown;

        private void SetNumber(ref string field, string? value, bool axis)
        {
            if (!SetProperty(ref field, value ?? string.Empty, axis ? nameof(AxisText) : nameof(TaskText)))
            {
                return;
            }

            var task = TryParse(_taskText, out var t) ? t : (int?)null;
            var ax = TryParse(_axisText, out var a) ? a : (int?)null;
            bool ok = TryParse(_taskText, out _) && TryParse(_axisText, out _);
            HasInputError = !ok;
            if (!ok)
            {
                return;
            }

            if (task == _column.Role.Task && ax == _column.Role.Axis)
            {
                return;
            }

            Apply(_column.Role.Item, task, ax);
        }

        private void Apply(ItemKind item, int? task, int? axis)
        {
            // 「不明な項目」のままなら元の項目名を残す。ほかの項目にしたら元の名前は持たない
            var role = new ColumnRole(item, task, axis, item == ItemKind.Unknown ? _column.Role.UnknownItemName : null);
            _column.SetRole(role, byUser: true);
            OnPropertyChanged(nameof(Item));
            OnPropertyChanged(nameof(RoleText));
            OnPropertyChanged(nameof(RoleEditedByUser));
            OnPropertyChanged(nameof(IsUnknown));
            _rolesChanged?.Invoke();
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

        private static int? ParseOrKeep(string text, int? current) => TryParse(text, out var v) ? v : current;

        private static string FormatInt(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>列と役割の画面の文字（列の選択と列の役割の一覧で共通）。</summary>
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
