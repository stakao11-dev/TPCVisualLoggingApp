using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.App.Views
{
    /// <summary>
    /// グラフの境界（GridSplitter）を動かして、グラフの広さを変えられるようにする（MVP の確認 #22）。
    /// Grid に <c>views:SplitLayout.Key="名前"</c> を付けると、次のことをする。
    /// - 動かした境界の位置（* の列・行の割合）を、DataContext の <see cref="ILayoutMemory"/> に覚える（タブを切り替えても残す）。
    /// - 画面ができたときに、覚えた位置に戻す。
    /// - 境界をダブルクリックすると、元の割合に戻す。
    /// 列・行が消えないよう、最小の大きさは各 ColumnDefinition・RowDefinition の MinWidth・MinHeight で決める（FR-031）。
    /// </summary>
    public static class SplitLayout
    {
        public static readonly DependencyProperty KeyProperty = DependencyProperty.RegisterAttached(
            "Key", typeof(string), typeof(SplitLayout), new PropertyMetadata(null, OnKeyChanged));

        private static readonly DependencyProperty DefaultsProperty = DependencyProperty.RegisterAttached(
            "Defaults", typeof(double[]), typeof(SplitLayout), new PropertyMetadata(null));

        public static string? GetKey(DependencyObject d) => (string?)d.GetValue(KeyProperty);

        public static void SetKey(DependencyObject d, string? value) => d.SetValue(KeyProperty, value);

        private static void OnKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Grid grid || e.OldValue != null)
            {
                return;
            }

            grid.SetValue(DefaultsProperty, Stars(grid));
            grid.Loaded += (_, __) => Restore(grid);
            grid.DataContextChanged += (_, __) => Restore(grid);
            grid.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, __) => Save(grid)));
            grid.AddHandler(Control.MouseDoubleClickEvent, new MouseButtonEventHandler((s, args) =>
            {
                // 入れ子の Grid の境界のダブルクリックも届くので、この Grid の境界のときだけ戻す
                if (args.OriginalSource is DependencyObject source && FindSplitter(source, grid) is { } splitter &&
                    ReferenceEquals(splitter.Parent, grid))
                {
                    Reset(grid);
                    args.Handled = true;
                }
            }));
        }

        /// <summary>列か行か（GridSplitter のある向き）。列の定義が 2 つ以上あれば列を使う。</summary>
        private static bool UsesColumns(Grid grid) => grid.ColumnDefinitions.Count > 1;

        /// <summary>* の列・行の今の割合（* でないものは 0）。</summary>
        private static double[] Stars(Grid grid) => UsesColumns(grid)
            ? grid.ColumnDefinitions.Select(c => c.Width.IsStar ? c.Width.Value : 0).ToArray()
            : grid.RowDefinitions.Select(r => r.Height.IsStar ? r.Height.Value : 0).ToArray();

        private static void Save(Grid grid)
        {
            if (Memory(grid) is not { } memory || GetKey(grid) is not { } key)
            {
                return;
            }

            // 動かしたあとの実際の幅（高さ）を、* の割合として覚える
            double[] values = UsesColumns(grid)
                ? grid.ColumnDefinitions.Select(c => c.Width.IsStar ? c.ActualWidth : 0).ToArray()
                : grid.RowDefinitions.Select(r => r.Height.IsStar ? r.ActualHeight : 0).ToArray();
            memory[key] = values;
        }

        private static void Restore(Grid grid)
        {
            if (Memory(grid) is { } memory && GetKey(grid) is { } key && memory.TryGetValue(key, out var values))
            {
                Apply(grid, values);
            }
            else if (grid.GetValue(DefaultsProperty) is double[] defaults)
            {
                Apply(grid, defaults);
            }
        }

        private static void Reset(Grid grid)
        {
            if (Memory(grid) is { } memory && GetKey(grid) is { } key)
            {
                memory.Remove(key);
            }

            if (grid.GetValue(DefaultsProperty) is double[] defaults)
            {
                Apply(grid, defaults);
            }
        }

        private static void Apply(Grid grid, double[] values)
        {
            if (UsesColumns(grid))
            {
                for (int i = 0; i < grid.ColumnDefinitions.Count && i < values.Length; i++)
                {
                    if (grid.ColumnDefinitions[i].Width.IsStar && values[i] > 0)
                    {
                        grid.ColumnDefinitions[i].Width = new GridLength(values[i], GridUnitType.Star);
                    }
                }
            }
            else
            {
                for (int i = 0; i < grid.RowDefinitions.Count && i < values.Length; i++)
                {
                    if (grid.RowDefinitions[i].Height.IsStar && values[i] > 0)
                    {
                        grid.RowDefinitions[i].Height = new GridLength(values[i], GridUnitType.Star);
                    }
                }
            }
        }

        private static IDictionary<string, double[]>? Memory(Grid grid) => (grid.DataContext as ILayoutMemory)?.SplitLayout;

        private static GridSplitter? FindSplitter(DependencyObject source, Grid grid)
        {
            var current = source;
            while (current != null && !ReferenceEquals(current, grid))
            {
                if (current is GridSplitter splitter)
                {
                    return splitter;
                }

                current = System.Windows.Media.VisualTreeHelper.GetParent(current);
            }

            return null;
        }
    }
}
