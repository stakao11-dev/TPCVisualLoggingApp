using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Persistence.UserSettings;
using TpcVisualLogging.ViewModels;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 目盛の操作（T088。User Story 4 の受け入れ条件 1〜6。FR-035〜FR-038）。
    /// 目盛を変えても計算し直さない（FR-013）。
    /// </summary>
    [TestFixture]
    public class ScaleEditingTests
    {
        private string _folder = string.Empty;

        [SetUp]
        public void CreateFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "TpcVisualLoggingTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void DeleteFolder()
        {
            try
            {
                Directory.Delete(_folder, recursive: true);
            }
            catch (IOException)
            {
            }
        }

        private static async Task<ServoResponseViewModel> Servo()
        {
            var vm = Create<ServoResponseViewModel>(ServoResponseModule.ModuleId, LoadSample("servosmpl1.csv"));
            vm.ControlCycleText = "4";
            await vm.RunAsync();
            return vm;
        }

        private static async Task<CircularityViewModel> Circle()
        {
            var vm = Create<CircularityViewModel>(CircularityModule.ModuleId, LoadSample("cirsmpl2.csv"));
            vm.RadiusText = "50000";
            vm.CenterXText = "750000";
            vm.CenterYText = "800000";
            await vm.RunAsync();
            return vm;
        }

        private static async Task<LinearityViewModel> Line()
        {
            var vm = Create<LinearityViewModel>(LinearityModule.ModuleId, LoadSample("linsmpl1.csv"));
            vm.StartXText = "0";
            vm.StartYText = "0";
            vm.EndXText = "300000";
            vm.EndYText = "400000";
            await vm.RunAsync();
            return vm;
        }

        private static ScaleAxisEditor Axis(AnalysisViewModelBase vm, string key) => vm.ScaleEditor.Axes.Single(a => a.Key == key);

        [Test]
        public async Task NumericInput_ChangesRange_WithoutRecalculating()
        {
            var vm = await Servo();
            var result = vm.Result;
            var analyzedAt = vm.LastAnalyzedAt;

            Axis(vm, ServoResponseViewModel.AxisTime).MinText = "0";
            Axis(vm, ServoResponseViewModel.AxisTime).MaxText = "1000";

            Assert.That(vm.Scale.Get(ServoResponseViewModel.AxisTime), Is.EqualTo(new AxisRange(0, 1000)));
            Assert.That(vm.Charts[0].XAxis.Range, Is.EqualTo(new AxisRange(0, 1000)), "その範囲で描く（受け入れ条件 2）");
            Assert.That(vm.Result, Is.SameAs(result), "目盛を変えても計算し直さない");
            Assert.That(vm.LastAnalyzedAt, Is.EqualTo(analyzedAt));
        }

        [Test]
        public async Task InvalidInput_DoesNotChangeRange()
        {
            var vm = await Servo();
            var time = Axis(vm, ServoResponseViewModel.AxisTime);

            time.MinText = "500";
            time.MaxText = "100";

            Assert.That(time.HasError, Is.True, "最小が最大以上なら誤り");
            Assert.That(vm.Scale.Get(ServoResponseViewModel.AxisTime), Is.Null);

            time.MaxText = "abc";
            Assert.That(time.HasError, Is.True);

            time.MaxText = "900";
            Assert.That(time.HasError, Is.False);
            Assert.That(vm.Scale.Get(ServoResponseViewModel.AxisTime), Is.EqualTo(new AxisRange(500, 900)));

            time.MinText = string.Empty;
            time.MaxText = string.Empty;
            Assert.That(vm.Scale.Get(ServoResponseViewModel.AxisTime), Is.Null, "両方を空にすると自動");
        }

        [Test]
        public async Task MouseWriteBack_UpdatesNumericFields()
        {
            var vm = await Servo();
            Assert.That(vm.Charts[0].XAxis.ScaleKey, Is.EqualTo(ServoResponseViewModel.AxisTime), "グラフの軸は目盛の名前を持つ（マウスで変えた範囲を書き戻すため。FR-035）");
            Assert.That(vm.Charts[0].YAxis.ScaleKey, Is.EqualTo(ServoResponseViewModel.AxisSpeed));

            vm.Scale.SetRanges(new Dictionary<string, AxisRange?>
            {
                [ServoResponseViewModel.AxisTime] = new AxisRange(10, 20),
                [ServoResponseViewModel.AxisSpeed] = new AxisRange(-5, 5),
            });

            Assert.That(Axis(vm, ServoResponseViewModel.AxisTime).MinText, Is.EqualTo(Text.FormatNumber(10)), "マウスで変えた範囲が帯の数値に出る");
            Assert.That(Axis(vm, ServoResponseViewModel.AxisSpeed).MaxText, Is.EqualTo(Text.FormatNumber(5)));
        }

        [Test]
        public void SetRanges_RaisesChangedOnce()
        {
            var scale = new ScaleState();
            int changed = 0;
            scale.Changed += (_, __) => changed++;

            scale.SetRanges(new Dictionary<string, AxisRange?> { ["X"] = new AxisRange(0, 1), ["Y"] = new AxisRange(0, 2) });

            Assert.That(changed, Is.EqualTo(1), "ホイールの 1 回で描き直しは 1 回");

            scale.ResetAxes("X");
            Assert.That(scale.Get("X"), Is.Null);
            Assert.That(scale.Get("Y"), Is.EqualTo(new AxisRange(0, 2)), "指定した軸だけを自動に戻す（ダブルクリックしたグラフの軸）");
        }

        [Test]
        public async Task ResetCommand_MakesAllAxesAuto()
        {
            var vm = await Servo();
            Axis(vm, ServoResponseViewModel.AxisTime).MinText = "0";
            Axis(vm, ServoResponseViewModel.AxisTime).MaxText = "1000";

            vm.ScaleEditor.ResetCommand.Execute(null);

            Assert.That(vm.Scale.Get(ServoResponseViewModel.AxisTime), Is.Null, "自動に戻す");
            Assert.That(Axis(vm, ServoResponseViewModel.AxisTime).MinText, Is.Empty);
            Assert.That(vm.Charts[0].XAxis.Range, Is.Null);
        }

        [TestCase(50, 1, 100)]
        [TestCase(50, -1, 20)]
        [TestCase(20, -1, 10)]
        [TestCase(10, -1, 5)]
        [TestCase(1, -1, 0.5)]
        [TestCase(30, 1, 50)]
        [TestCase(30, -1, 20)]
        [TestCase(100, 2, 500)]
        public void DeviationScale_StepsBy125(double current, int steps, double expected)
        {
            Assert.That(ScaleState.StepDeviationScale(current, steps), Is.EqualTo(expected).Within(1e-12), "1・2・5 の刻み（受け入れ条件 3）");
        }

        [Test]
        public async Task DeviationScaleByMouse_RedrawsOnlyScaledPositions()
        {
            var vm = await Circle();
            var result = vm.Result;

            vm.Scale.DeviationScale = ScaleState.StepDeviationScale(vm.Scale.DeviationScale ?? 50, 1);

            Assert.That(vm.Scale.DeviationScale, Is.EqualTo(100));
            Assert.That(vm.DeviationScaleText, Is.EqualTo(Text.FormatNumber(100)), "マウスで変えた偏差スケールが帯の数値に出る");
            Assert.That(vm.Charts[0].AppliedSettingsText, Does.Contain("100"));
            Assert.That(vm.Result, Is.SameAs(result), "ずれの拡大だけを描き直し、計算し直さない");
        }

        [Test]
        public async Task Linearity_IndexAxisIsShared_VerticalAxesArePerChart()
        {
            var vm = await Line();

            Assert.That(vm.ScaleEditor.Axes.Select(a => a.Key), Is.EqualTo(new[]
            {
                LinearityViewModel.AxisLocusX, LinearityViewModel.AxisLocusY, LinearityViewModel.AxisIndex,
                LinearityViewModel.AxisL, LinearityViewModel.AxisEx, LinearityViewModel.AxisEy,
            }));

            Axis(vm, LinearityViewModel.AxisIndex).MinText = "100";
            Axis(vm, LinearityViewModel.AxisIndex).MaxText = "200";
            Axis(vm, LinearityViewModel.AxisL).MinText = "0";
            Axis(vm, LinearityViewModel.AxisL).MaxText = "5";

            var l = vm.Charts.Single(c => c.Name == "L");
            var ex = vm.Charts.Single(c => c.Name == "Ex");
            var ey = vm.Charts.Single(c => c.Name == "Ey");
            Assert.That(new[] { l, ex, ey }.Select(c => c.XAxis.Range), Is.All.EqualTo(new AxisRange(100, 200)), "横軸は 3 つで共通（受け入れ条件 6）");
            Assert.That(l.YAxis.Range, Is.EqualTo(new AxisRange(0, 5)));
            Assert.That(ex.YAxis.Range, Is.Null, "縦軸はグラフごと");
        }

        [Test]
        public async Task ScaleText_ShowsCurrentValuesIncludingAuto()
        {
            var vm = await Servo();
            Assert.That(vm.Charts[0].ScaleText, Does.Contain(Text.Get("Scale_Auto")), "自動の軸も今の目盛として出す（FR-038）");

            Axis(vm, ServoResponseViewModel.AxisTime).MinText = "0";
            Axis(vm, ServoResponseViewModel.AxisTime).MaxText = "1000";

            Assert.That(vm.Charts[0].ScaleText, Does.Contain("1000").Or.Contain("1,000"), "グラフの隅に今の目盛の値（受け入れ条件 5）");

            var circle = await Circle();
            Assert.That(circle.Charts[0].ScaleText, Does.Contain("58333"), "真円精度は初めの ±7R/6 を今の目盛として出す");
        }

        [Test]
        public async Task SavedScales_SaveAndLoadAfterRestart()
        {
            var vm = await Circle();
            var store = new SavedScaleStore(_folder);
            var saved = new SavedScalesViewModel(store, CircularityModule.ModuleId, () => vm.Scale, confirm: null);
            vm.Scale.SetRanges(new Dictionary<string, AxisRange?> { [CircularityViewModel.AxisX] = new AxisRange(-60000, 60000) });
            vm.Scale.DeviationScale = 20;

            saved.NewName = "真円 ±60000、スケール 20";
            saved.SaveCommand.Execute(null);
            Assert.That(saved.Names, Is.EqualTo(new[] { "真円 ±60000、スケール 20" }));

            // 起動し直して、同じ種類の解析で呼び出す（受け入れ条件 4）
            var other = await Circle();
            var loaded = new SavedScalesViewModel(new SavedScaleStore(_folder), CircularityModule.ModuleId, () => other.Scale, confirm: null);
            Assert.That(loaded.Names, Is.EqualTo(new[] { "真円 ±60000、スケール 20" }));
            loaded.SelectedName = "真円 ±60000、スケール 20";
            loaded.LoadCommand.Execute(null);

            Assert.That(other.Scale.Get(CircularityViewModel.AxisX), Is.EqualTo(new AxisRange(-60000, 60000)));
            Assert.That(other.Scale.DeviationScale, Is.EqualTo(20));
            Assert.That(other.DeviationScaleText, Is.EqualTo(Text.FormatNumber(20)));

            var servoNames = new SavedScalesViewModel(new SavedScaleStore(_folder), ServoResponseModule.ModuleId, () => new ScaleState(), confirm: null);
            Assert.That(servoNames.Names, Is.Empty, "ほかの種類の解析には出さない");
        }

        [Test]
        public async Task SavedScales_AsksBeforeOverwriting()
        {
            var vm = await Circle();
            var confirm = new AnalysisFirstFlowTests.FakeConfirm { Answer = false };
            var saved = new SavedScalesViewModel(new SavedScaleStore(_folder), CircularityModule.ModuleId, () => vm.Scale, confirm);
            vm.Scale.DeviationScale = 20;
            saved.NewName = "A";
            saved.SaveCommand.Execute(null);
            Assert.That(confirm.Asked, Is.Empty, "初めての名前は確かめない");

            vm.Scale.DeviationScale = 50;
            saved.SaveCommand.Execute(null);

            Assert.That(confirm.Asked, Has.Count.EqualTo(1), "同じ名前で保存するときは上書きするか確かめる");
            Assert.That(new SavedScaleStore(_folder).Load().Scales.Single().Scale.DeviationScale, Is.EqualTo(20), "「いいえ」なら上書きしない");

            confirm.Answer = true;
            saved.SaveCommand.Execute(null);
            Assert.That(new SavedScaleStore(_folder).Load().Scales.Single().Scale.DeviationScale, Is.EqualTo(50));
        }

        [Test]
        public void SavedScales_BrokenFileIsReported()
        {
            File.WriteAllText(Path.Combine(_folder, "scales.json"), "{ 壊れている");

            var saved = new SavedScalesViewModel(new SavedScaleStore(_folder), CircularityModule.ModuleId, () => new ScaleState(), confirm: null);

            Assert.That(saved.Notice, Is.Not.Empty, "読めなかったことを知らせる");
            Assert.That(saved.Names, Is.Empty);
        }

        [Test]
        public async Task TabsGetSavedScalesFromMainViewModel()
        {
            var main = new TpcVisualLogging.ViewModels.Shell.MainViewModel(
                AnalysisModuleRegistry.Discover(typeof(TpcVisualLogging.ViewModels.Shell.MainViewModel).Assembly),
                messages: new AnalysisFirstFlowTests.NullMessages(),
                confirm: new AnalysisFirstFlowTests.FakeConfirm(),
                savedScales: new SavedScaleStore(_folder));
            var tab = main.OpenAnalysis(CircularityModule.ModuleId);
            await main.OpenCsvAsync(Support.RepoPaths.Sample("cirsmpl1.csv"));

            Assert.That(tab.ViewModel.ScaleEditor.SavedScales, Is.Not.Null, "保存した目盛は帯の「目盛」から使える");
        }
    }
}
