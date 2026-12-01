using System.Windows.Controls;
using TpcVisualLogging.App.Composition;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;

namespace TpcVisualLogging.App.Analyses
{
    /// <summary>サーボ応答精度の画面（T061）。</summary>
    [AnalysisView(typeof(ServoResponseViewModel))]
    public partial class ServoResponseView : UserControl
    {
        public ServoResponseView()
        {
            InitializeComponent();
        }
    }
}
