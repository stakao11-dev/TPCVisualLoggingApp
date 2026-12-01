using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.Linearity;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>直線精度の画面（T063）。</summary>
    [AnalysisView(typeof(LinearityViewModel))]
    public partial class LinearityView : UserControl
    {
        public LinearityView()
        {
            InitializeComponent();
        }
    }
}
