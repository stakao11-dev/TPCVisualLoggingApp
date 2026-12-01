using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.Linearity;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>直線精度のグラフ（T063、T142。</summary>
    [AnalysisView(typeof(LinearityViewModel), AnalysisViewPart.Charts)]
    public partial class LinearityChartsView : UserControl
    {
        public LinearityChartsView()
        {
            InitializeComponent();
        }
    }
}
