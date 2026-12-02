using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.Linearity;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>直線精度の目盛の帯（T151。L・Ex・Ey の横軸の選び方）。</summary>
    [AnalysisView(typeof(LinearityViewModel), AnalysisViewPart.Scale)]
    public partial class LinearityScaleView : UserControl
    {
        public LinearityScaleView()
        {
            InitializeComponent();
        }
    }
}
