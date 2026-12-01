using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>サーボ応答精度の解析の設定（制御周期と単位。</summary>
    [AnalysisView(typeof(ServoResponseViewModel), AnalysisViewPart.Settings)]
    public partial class ServoResponseSettingsView : UserControl
    {
        public ServoResponseSettingsView()
        {
            InitializeComponent();
        }
    }
}
