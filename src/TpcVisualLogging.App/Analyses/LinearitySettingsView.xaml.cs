using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.Linearity;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>直線精度の解析の設定（基準直線と範囲。</summary>
    [AnalysisView(typeof(LinearityViewModel), AnalysisViewPart.Settings)]
    public partial class LinearitySettingsView : UserControl
    {
        public LinearitySettingsView()
        {
            InitializeComponent();
        }
    }
}
