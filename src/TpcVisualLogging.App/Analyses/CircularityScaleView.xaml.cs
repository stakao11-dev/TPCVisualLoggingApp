using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.Circularity;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>真円精度の目盛の帯（偏差スケール。</summary>
    [AnalysisView(typeof(CircularityViewModel), AnalysisViewPart.Scale)]
    public partial class CircularityScaleView : UserControl
    {
        public CircularityScaleView()
        {
            InitializeComponent();
        }
    }
}
