using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.Linearity;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>直線精度の帯の「表示」（L・Ex・Ey の横軸の選び方。FR-034b、ADR-019）。</summary>
    [AnalysisView(typeof(LinearityViewModel), AnalysisViewPart.Display)]
    public partial class LinearityDisplayView : UserControl
    {
        public LinearityDisplayView()
        {
            InitializeComponent();
        }
    }
}
