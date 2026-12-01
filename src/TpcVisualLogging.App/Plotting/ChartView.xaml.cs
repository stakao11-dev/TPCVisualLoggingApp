using System.Windows;
using System.Windows.Controls;
using TpcVisualLogging.Plotting;
using TpcVisualLogging.ViewModels.Charts;

namespace TpcVisualLogging.App.Plotting
{
    /// <summary>
    /// グラフの画面（T037）。<see cref="Model"/> が変わったら、<see cref="ChartRenderer"/> で描き直す。
    /// マウスでの目盛の操作（FR-035）は US4（T093）で足す。
    /// </summary>
    public partial class ChartView : UserControl
    {
        public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(
            nameof(Model), typeof(ChartModel), typeof(ChartView), new PropertyMetadata(null, OnModelChanged));

        public ChartView()
        {
            InitializeComponent();
        }

        public ChartModel? Model
        {
            get => (ChartModel?)GetValue(ModelProperty);
            set => SetValue(ModelProperty, value);
        }

        private static void OnModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var view = (ChartView)d;
            if (e.NewValue is ChartModel model)
            {
                // 注記はグラフの下（XAML）に出すので、グラフの中には描かない
                ChartRenderer.Apply(view.Plot.Plot, model, includeNotes: false);
            }
            else
            {
                view.Plot.Plot.Clear();
            }

            view.Plot.Refresh();
        }
    }
}
