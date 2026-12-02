using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.Circularity;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>真円精度のグラフ（T062、T142。</summary>
    [AnalysisView(typeof(CircularityViewModel), AnalysisViewPart.Charts)]
    public partial class CircularityChartsView : UserControl
    {
        public CircularityChartsView()
        {
            InitializeComponent();
        }
    }
}
