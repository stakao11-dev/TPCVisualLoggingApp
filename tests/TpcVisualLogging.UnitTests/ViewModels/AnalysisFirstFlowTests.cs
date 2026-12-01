using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.Localization;
using TpcVisualLogging.ViewModels.Analyses.Circularity;
using TpcVisualLogging.ViewModels.Analyses.Linearity;
using TpcVisualLogging.ViewModels.Analyses.ServoResponse;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Shell;
using static TpcVisualLogging.UnitTests.ViewModels.AnalysisViewModelTestHelper;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// 解析を先に選び、そのタブにデータを読み込む流れ（T135。ADR-016、FR-011、FR-012、FR-015、FR-029、spec の Edge Cases）。
    /// </summary>
    [TestFixture]
    public class AnalysisFirstFlowTests
    {
        internal sealed class FakeConfirm : IConfirmService
        {
            public bool Answer { get; set; } = true;

            public List<string> Asked { get; } = new List<string>();

            public bool Confirm(string title, string message)
            {
                Asked.Add(message);
                return Answer;
            }
        }

        internal sealed class NullMessages : IMessageService
        {
            public int ImportErrorCount { get; private set; }

            public void ShowImportErrors(string fileName, IReadOnlyList<string> messages, int totalCount) => ImportErrorCount++;

            public void ShowMessage(string title, string message)
            {
            }
        }

        private static MainViewModel CreateMain(FakeConfirm? confirm = null, NullMessages? messages = null) =>
            new MainViewModel(
                AnalysisModuleRegistry.Discover(typeof(MainViewModel).Assembly),
                messages: messages ?? new NullMessages(),
                confirm: confirm ?? new FakeConfirm());

        private static string Sample(string file) => Support.RepoPaths.Sample(file);

        [Test]
        public void ChoosingAnalysis_CreatesEmptyTab()
        {
            var main = CreateMain();
            Assert.That(main.HasNoTabs, Is.True, "タブが 1 つもないときは最初の画面を出す");

            var tab = main.OpenAnalysis(LinearityModule.ModuleId);

            Assert.That(main.Host.Tabs.Single(), Is.SameAs(tab));
            Assert.That(main.Host.SelectedTab, Is.SameAs(tab));
            Assert.That(tab.ViewModel.HasData, Is.False);
            Assert.That(tab.ViewModel.Dataset, Is.Null);
            Assert.That(tab.Header, Is.EqualTo(Strings.Analysis_Linearity));
            Assert.That(main.HasNoTabs, Is.False);
        }

        [Test]
        public async Task OpenCsv_LoadsIntoSelectedTab()
        {
            var main = CreateMain();
            var tab = main.OpenAnalysis(LinearityModule.ModuleId);

            bool ok = await main.OpenCsvAsync(Sample("linsmpl1.csv"));

            Assert.That(ok, Is.True);
            Assert.That(tab.ViewModel.Dataset!.PointCount, Is.EqualTo(1743));
            Assert.That(tab.Header, Is.EqualTo(Strings.Analysis_Linearity + " - linsmpl1.csv"));
            Assert.That(tab.ViewModel.SelectedColumns, Is.EqualTo(new int?[] { 0, 1 }), "読み込んだときに解析の決まりで列を選ぶ（FR-015）");
            var line = (LinearityViewModel)tab.ViewModel;
            Assert.That(line.EndXText, Is.EqualTo("300001"), "直線精度は読み込んだときに初期値が入る（FR-029）");
            Assert.That(line.IsInitialGuess, Is.True);
            Assert.That(tab.ViewModel.ColumnNames, Is.EqualTo(new[] { "機械位置[TASK0_AX1]", "機械位置[TASK0_AX2]" }), "説明行は列の名前としてそのまま出す（FR-002）");
        }

        [Test]
        public async Task OpenCsv_WithoutTab_DoesNothing()
        {
            var main = CreateMain();

            bool ok = await main.OpenCsvAsync(Sample("linsmpl1.csv"));

            Assert.That(ok, Is.False);
            Assert.That(main.Host.Tabs, Is.Empty);
        }

        [Test]
        public async Task OpenCsv_IntoTabWithData_AsksAndReplaces()
        {
            var confirm = new FakeConfirm { Answer = true };
            var main = CreateMain(confirm);
            var tab = main.OpenAnalysis(LinearityModule.ModuleId);
            await main.OpenCsvAsync(Sample("linsmpl1.csv"));
            var line = (LinearityViewModel)tab.ViewModel;
            await line.RunAsync();
            Assert.That(line.HasApplied, Is.True);

            bool ok = await main.OpenCsvAsync(Sample("linsmpl2.csv"));

            Assert.That(ok, Is.True);
            Assert.That(confirm.Asked, Has.Count.EqualTo(1), "データのあるタブでは、置き換える前に確かめる");
            Assert.That(tab.ViewModel.Dataset!.SourceFileName, Is.EqualTo("linsmpl2.csv"));
            Assert.That(line.HasApplied, Is.False, "グラフは「解析」を押し直すまで出さない");
            Assert.That(line.Charts, Is.Empty);
            Assert.That(line.EndXText, Is.EqualTo("-399999"), "直線精度の初期値は新しいデータで入れ直す");
        }

        [Test]
        public async Task OpenCsv_NotifiesInitialGuessToView()
        {
            // 空のタブの画面は、データを読み込む前にできている。初期値は値が変わった知らせで画面に出る（MVP の確認 #9）
            var main = CreateMain();
            var tab = main.OpenAnalysis(LinearityModule.ModuleId);
            var changed = new List<string?>();
            tab.ViewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            await main.OpenCsvAsync(Sample("linsmpl1.csv"));

            Assert.That(changed, Is.SupersetOf(new[]
            {
                nameof(LinearityViewModel.StartXText), nameof(LinearityViewModel.StartYText),
                nameof(LinearityViewModel.EndXText), nameof(LinearityViewModel.EndYText),
                nameof(LinearityViewModel.RangeStartText), nameof(LinearityViewModel.RangeEndText),
                nameof(LinearityViewModel.IsInitialGuess),
            }));
        }

        /// <summary>3 つの解析の入力欄（名前が Text で終わる、書き込める string のプロパティ）は、変えるとその名前で画面に知らせる。</summary>
        [TestCase(ServoResponseModule.ModuleId)]
        [TestCase(CircularityModule.ModuleId)]
        [TestCase(LinearityModule.ModuleId)]
        public void InputFields_NotifyWithTheirOwnName(string moduleId)
        {
            var main = CreateMain();
            var vm = main.OpenAnalysis(moduleId).ViewModel;
            var inputs = vm.GetType().GetProperties()
                .Where(p => p.PropertyType == typeof(string) && p.Name.EndsWith("Text", StringComparison.Ordinal) && p.CanWrite && p.SetMethod!.IsPublic)
                .ToList();
            Assert.That(inputs, Is.Not.Empty);

            foreach (var input in inputs)
            {
                var changed = new List<string?>();
                void Handler(object? s, System.ComponentModel.PropertyChangedEventArgs e) => changed.Add(e.PropertyName);
                vm.PropertyChanged += Handler;
                input.SetValue(vm, "12345");
                vm.PropertyChanged -= Handler;

                Assert.That(changed, Does.Contain(input.Name), input.Name + " を変えたら、その名前で知らせる");
            }
        }

        [Test]
        public async Task OpenCsv_IntoTabWithData_KeepsInputSettingsOfOtherAnalyses()
        {
            var main = CreateMain(new FakeConfirm { Answer = true });
            var tab = main.OpenAnalysis(CircularityModule.ModuleId);
            await main.OpenCsvAsync(Sample("cirsmpl1.csv"));
            var circle = (CircularityViewModel)tab.ViewModel;
            circle.RadiusText = "50000";

            await main.OpenCsvAsync(Sample("cirsmpl2.csv"));

            Assert.That(circle.RadiusText, Is.EqualTo("50000"), "置き換えても入力欄の値は残す");
        }

        [Test]
        public async Task OpenCsv_DeclinedReplacement_KeepsData()
        {
            var main = CreateMain(new FakeConfirm { Answer = false });
            var tab = main.OpenAnalysis(LinearityModule.ModuleId);
            await main.OpenCsvAsync(Sample("linsmpl1.csv"));

            bool ok = await main.OpenCsvAsync(Sample("linsmpl2.csv"));

            Assert.That(ok, Is.False);
            Assert.That(tab.ViewModel.Dataset!.SourceFileName, Is.EqualTo("linsmpl1.csv"));
        }

        [Test]
        public async Task FailedImport_KeepsPreviousData()
        {
            var messages = new NullMessages();
            var main = new MainViewModel(
                AnalysisModuleRegistry.Discover(typeof(MainViewModel).Assembly),
                messages: messages,
                confirm: new FakeConfirm(),
                sourceFactory: path => path.EndsWith("bad.csv", StringComparison.Ordinal)
                    ? new FailingSource()
                    : (IDatasetSource)new CsvImporter(path));
            var tab = main.OpenAnalysis(ServoResponseModule.ModuleId);
            await main.OpenCsvAsync(Sample("servosmpl1.csv"));

            bool ok = await main.OpenCsvAsync("bad.csv");

            Assert.That(ok, Is.False);
            Assert.That(messages.ImportErrorCount, Is.EqualTo(1));
            Assert.That(tab.ViewModel.Dataset!.SourceFileName, Is.EqualTo("servosmpl1.csv"));
        }

        [Test]
        public async Task SameFileInTwoTabs_EachTabHasItsOwnData()
        {
            var main = CreateMain();
            var circleTab = main.OpenAnalysis(CircularityModule.ModuleId);
            await main.OpenCsvAsync(Sample("cirsmpl1.csv"));
            var lineTab = main.OpenAnalysis(LinearityModule.ModuleId);
            await main.OpenCsvAsync(Sample("cirsmpl1.csv"));

            Assert.That(circleTab.ViewModel.Dataset, Is.Not.SameAs(lineTab.ViewModel.Dataset));
            Assert.That(circleTab.Header, Does.StartWith(Strings.Analysis_Circularity));
            Assert.That(lineTab.Header, Does.StartWith(Strings.Analysis_Linearity));
        }

        [Test]
        public async Task RunWithoutData_ShowsError()
        {
            var main = CreateMain();
            var tab = main.OpenAnalysis(ServoResponseModule.ModuleId);

            await tab.ViewModel.RunAsync();

            Assert.That(tab.ViewModel.ValidationMessages.Single(), Is.EqualTo(string.Format(Strings.Error_NoData, Strings.Field_Data)));
        }

        private sealed class FailingSource : IDatasetSource
        {
            public Task<ImportResult> LoadAsync(IProgress<double>? progress, CancellationToken cancellationToken) =>
                Task.FromResult(ImportResult.Failure(new[] { new ImportError(ImportErrorKind.EmptyFile, 0) }, 1));
        }
    }
}
