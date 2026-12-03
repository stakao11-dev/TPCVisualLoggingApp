using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>サーボ応答精度の帯の「表示」（第 1 列・第 2 列の表示・非表示。FR-019、ADR-019）。</summary>
    [AnalysisView(typeof(ServoResponseViewModel), AnalysisViewPart.Display)]
    public partial class ServoResponseDisplayView : UserControl
    {
        public ServoResponseDisplayView()
        {
            InitializeComponent();
        }
    }
}
