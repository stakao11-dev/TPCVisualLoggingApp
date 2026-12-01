using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>サーボ応答精度の目盛の帯（列の表示・非表示。</summary>
    [AnalysisView(typeof(ServoResponseViewModel), AnalysisViewPart.Scale)]
    public partial class ServoResponseScaleView : UserControl
    {
        public ServoResponseScaleView()
        {
            InitializeComponent();
        }
    }
}
