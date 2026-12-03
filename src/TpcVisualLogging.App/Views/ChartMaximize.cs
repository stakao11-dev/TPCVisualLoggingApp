using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using TpcVisualLogging.App.Plotting;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.App.Views
{
    /// <summary>
    /// 複数のグラフを出す場所で、1 つのグラフだけを場所いっぱいに出す（FR-031a、ADR-020）。
    /// グラフを並べた Grid に <c>views:ChartMaximize.Scope="True"</c> を付けると、次のことをする。
    /// - 中のグラフ（<see cref="ChartView"/>）の右上の隅に「最大化／元に戻す」のボタンを出す（<see cref="AvailableProperty"/>）。
    /// - DataContext の <see cref="ILayoutMemory.MaximizedChart"/> と同じ名前のグラフを、Grid のすべての行・列にまたがらせ、
    ///   ほかのグラフと境界を隠す。null に戻ったら、またがり方と見え方を元に戻す。
    /// 行・列の大きさ（境界の位置。<see cref="SplitLayout"/>）は変えないので、元に戻すと大きくする前の位置になる。
    /// 解析の名前では分岐しない（原則 III）。どのグラフかは、グラフのモデルの名前（<c>ChartModel.Name</c>）で見分ける。
    /// </summary>
    public static class ChartMaximize
    {
        public static readonly DependencyProperty ScopeProperty = DependencyProperty.RegisterAttached(
            "Scope", typeof(bool), typeof(ChartMaximize), new PropertyMetadata(false, OnScopeChanged));

        /// <summary>このグラフに「最大化」のボタンを出すか（Scope の Grid の中で true。中の部品に受け継ぐ）。</summary>
        public static readonly DependencyProperty AvailableProperty = DependencyProperty.RegisterAttached(
            "Available", typeof(bool), typeof(ChartMaximize), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

        /// <summary>このグラフを大きくしているか（グラフのボタンの切り替えの状態に使う）。</summary>
        public static readonly DependencyProperty IsMaximizedProperty = DependencyProperty.RegisterAttached(
            "IsMaximized", typeof(bool), typeof(ChartMaximize), new PropertyMetadata(false));

        private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
            "State", typeof(ScopeState), typeof(ChartMaximize), new PropertyMetadata(null));

        public static bool GetScope(DependencyObject d) => (bool)d.GetValue(ScopeProperty);

        public static void SetScope(DependencyObject d, bool value) => d.SetValue(ScopeProperty, value);

        public static bool GetAvailable(DependencyObject d) => (bool)d.GetValue(AvailableProperty);

        public static void SetAvailable(DependencyObject d, bool value) => d.SetValue(AvailableProperty, value);

        public static bool GetIsMaximized(DependencyObject d) => (bool)d.GetValue(IsMaximizedProperty);

        public static void SetIsMaximized(DependencyObject d, bool value) => d.SetValue(IsMaximizedProperty, value);

        /// <summary>グラフの隅のボタンを押した。そのグラフを大きくするか、すべてに戻す。</summary>
        public static void Toggle(ChartView chart)
        {
            if (chart.DataContext is ILayoutMemory memory && chart.Model?.Name is { } name)
            {
                memory.ToggleMaximizedChart(name);
            }
        }

        private static void OnScopeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Grid grid || !(bool)e.NewValue || grid.GetValue(StateProperty) != null)
            {
                return;
            }

            var state = new ScopeState(grid);
            grid.SetValue(StateProperty, state);
            SetAvailable(grid, true);
            grid.Loaded += (_, __) => state.Attach();
            grid.Unloaded += (_, __) => state.Detach();
            grid.DataContextChanged += (_, __) =>
            {
                if (grid.IsLoaded)
                {
                    state.Attach();
                }
            };
        }

        /// <summary>1 つの Scope の Grid の状態（見ている DataContext と、元に戻すための記録）。</summary>
        private sealed class ScopeState
        {
            private readonly Grid _root;
            private readonly List<Action> _undo = new List<Action>();
            private INotifyPropertyChanged? _source;
            private bool _pending;

            public ScopeState(Grid root)
            {
                _root = root;
            }

            public void Attach()
            {
                Detach();
                _source = _root.DataContext as INotifyPropertyChanged;
                if (_source != null)
                {
                    _source.PropertyChanged += OnSourceChanged;
                }

                Schedule();
            }

            public void Detach()
            {
                if (_source != null)
                {
                    _source.PropertyChanged -= OnSourceChanged;
                    _source = null;
                }
            }

            private void OnSourceChanged(object? sender, PropertyChangedEventArgs e)
            {
                // 大きくするグラフが変わったとき、グラフが作り直されたとき（名前で探し直す）
                if (e.PropertyName == nameof(ILayoutMemory.MaximizedChart) ||
                    e.PropertyName == "Charts" || e.PropertyName == "HasApplied")
                {
                    Schedule();
                }
            }

            /// <summary>グラフのモデルの結び付けが済んでから並べ直す。</summary>
            private void Schedule()
            {
                if (_pending)
                {
                    return;
                }

                _pending = true;
                _root.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                {
                    _pending = false;
                    Apply();
                }));
            }

            private void Apply()
            {
                Restore();
                string? name = (_root.DataContext as ILayoutMemory)?.MaximizedChart;
                ChartView? target = null;
                foreach (var chart in Charts(_root))
                {
                    bool match = name != null && target == null && chart.Model?.Name == name;
                    if (match)
                    {
                        target = chart;
                    }

                    chart.SetCurrentValue(IsMaximizedProperty, match);
                }

                if (target == null)
                {
                    return;
                }

                // 大きくするグラフから Scope の Grid まで、各段で Grid のすべての行・列にまたがらせ、同じ段のほかの部品を隠す
                FrameworkElement current = target;
                while (current.Parent is Grid parent)
                {
                    Span(current, parent);
                    foreach (UIElement sibling in parent.Children)
                    {
                        if (!ReferenceEquals(sibling, current))
                        {
                            Hide(sibling);
                        }
                    }

                    if (ReferenceEquals(parent, _root))
                    {
                        break;
                    }

                    current = parent;
                }
            }

            private void Restore()
            {
                for (int i = _undo.Count - 1; i >= 0; i--)
                {
                    _undo[i]();
                }

                _undo.Clear();
            }

            private void Span(FrameworkElement element, Grid parent)
            {
                Remember(element, Grid.RowProperty);
                Remember(element, Grid.ColumnProperty);
                Remember(element, Grid.RowSpanProperty);
                Remember(element, Grid.ColumnSpanProperty);
                Grid.SetRow(element, 0);
                Grid.SetColumn(element, 0);
                Grid.SetRowSpan(element, Math.Max(1, parent.RowDefinitions.Count));
                Grid.SetColumnSpan(element, Math.Max(1, parent.ColumnDefinitions.Count));
            }

            private void Hide(UIElement element)
            {
                Remember(element, UIElement.VisibilityProperty);
                element.Visibility = Visibility.Collapsed;
            }

            /// <summary>値を元に戻す処理を記録する（結び付け（Binding）なら結び付け直す）。</summary>
            private void Remember(DependencyObject d, DependencyProperty property)
            {
                object local = d.ReadLocalValue(property);
                _undo.Add(() =>
                {
                    if (local is BindingExpressionBase binding)
                    {
                        BindingOperations.SetBinding(d, property, binding.ParentBindingBase);
                    }
                    else if (local == DependencyProperty.UnsetValue)
                    {
                        d.ClearValue(property);
                    }
                    else
                    {
                        d.SetValue(property, local);
                    }
                });
            }

            private static IEnumerable<ChartView> Charts(DependencyObject parent)
            {
                int count = VisualTreeHelper.GetChildrenCount(parent);
                for (int i = 0; i < count; i++)
                {
                    var child = VisualTreeHelper.GetChild(parent, i);
                    if (child is ChartView chart)
                    {
                        yield return chart;
                        continue;
                    }

                    foreach (var nested in Charts(child))
                    {
                        yield return nested;
                    }
                }
            }
        }
    }
}
