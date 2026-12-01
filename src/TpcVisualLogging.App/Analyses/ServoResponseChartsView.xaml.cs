using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>サーボ応答精度のグラフ（T061。</summary>
    [AnalysisView(typeof(ServoResponseViewModel), AnalysisViewPart.Charts)]
    public partial class ServoResponseChartsView : UserControl
    {
        public ServoResponseChartsView()
        {
            InitializeComponent();
        }
    }
}
