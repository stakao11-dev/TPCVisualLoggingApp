using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.Circularity;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>真円精度の解析の設定（半径、中心、偏差スケール。FR-022、ADR-019）。</summary>
    [AnalysisView(typeof(CircularityViewModel), AnalysisViewPart.Settings)]
    public partial class CircularitySettingsView : UserControl
    {
        public CircularitySettingsView()
        {
            InitializeComponent();
        }
    }
}
