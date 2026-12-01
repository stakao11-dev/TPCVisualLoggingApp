using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.Circularity;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>真円精度の画面（T062）。</summary>
    [AnalysisView(typeof(CircularityViewModel))]
    public partial class CircularityView : UserControl
    {
        public CircularityView()
        {
            InitializeComponent();
        }
    }
}
