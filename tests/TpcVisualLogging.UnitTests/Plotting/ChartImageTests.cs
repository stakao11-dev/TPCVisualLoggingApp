using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Plotting;
using TpcVisualLogging.UnitTests.Support;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Charts;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.Plotting
{
    /// <summary>
    /// グラフの見た目を正解の画像と比べる（T050。ADR-013。画像の比較は少数に絞る）。
    /// 正解の画像（Baselines/）は、人が見て正しいと判断したときだけ置く（research R16）。
    /// 正解の画像がないときは、描いた画像を TestResults/images/ に書き、結果を「保留」にする。
    /// </summary>
    [TestFixture]
    [SetCulture("en-US")]
    [SetUICulture("en-US")]
    public class ChartImageTests
    {
        private const int Width = 900;
        private const int Height = 650;

        private static void Check(string name, ChartModel chart)
        {
            byte[] png = ChartRenderer.RenderToPng(chart, Width, Height);
            var result = ImageComparer.Compare(name, png);
            if (!result.HasBaseline)
            {
                Assert.Inconclusive($"正解の画像がない。{result.ActualPath} を人が見て、正しければ {ImageComparer.BaselineDir} に {name}.png として置く。");
            }

            Assert.That(result.IsSame, Is.True, result.ToString());
        }

        [Test]
        public async Task ServoResponse_Servosmpl1()
        {
            var vm = Create<ServoResponseViewModel>(ServoResponseModule.ModuleId, LoadSample("servosmpl1.csv"));
            vm.ControlCycleText = "4";
            await vm.RunAsync();

            Check("servo_servosmpl1", vm.Charts[0]);
        }

        /// <summary>日本語の画面（注記や凡例の日本語が □ にならないこと。MVP の確認 #1）。</summary>
        [Test]
        [SetCulture("ja-JP")]
        [SetUICulture("ja-JP")]
        public async Task ServoResponse_Servosmpl1_Japanese()
        {
            var vm = Create<ServoResponseViewModel>(ServoResponseModule.ModuleId, LoadSample("servosmpl1.csv"));
            vm.ControlCycleText = "4";
            await vm.RunAsync();

            Check("servo_servosmpl1_ja", vm.Charts[0]);
        }

        [Test]
        [SetCulture("ja-JP")]
        [SetUICulture("ja-JP")]
        public async Task Circularity_Cirsmpl2_Japanese()
        {
            var vm = Create<CircularityViewModel>(CircularityModule.ModuleId, LoadSample("cirsmpl2.csv"));
            vm.RadiusText = "50000";
            vm.CenterXText = "750000";
            vm.CenterYText = "800000";
            vm.DeviationScaleText = "50";
            await vm.RunAsync();

            Check("circle_cirsmpl2_ja", vm.Charts[0]);
        }

        [Test]
        public async Task Circularity_Cirsmpl2()
        {
            var vm = Create<CircularityViewModel>(CircularityModule.ModuleId, LoadSample("cirsmpl2.csv"));
            vm.RadiusText = "50000";
            vm.CenterXText = "750000";
            vm.CenterYText = "800000";
            vm.DeviationScaleText = "50";
            await vm.RunAsync();

            Check("circle_cirsmpl2", vm.Charts[0]);
        }

        [Test]
        public async Task Linearity_Linsmpl1()
        {
            var vm = Create<LinearityViewModel>(LinearityModule.ModuleId, LoadSample("linsmpl1.csv"));
            vm.StartXText = "0";
            vm.EndXText = "300000";
            await vm.RunAsync();

            Check("line_linsmpl1_locus", vm.Charts[0]);
            Check("line_linsmpl1_L", vm.Charts[1]);
        }
    }
}
