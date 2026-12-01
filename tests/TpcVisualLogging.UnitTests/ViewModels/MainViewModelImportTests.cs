using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.Localization;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>
    /// CSV を開く（T059。FR-002、FR-009、FR-010、FR-046、spec の Edge Cases「非常に大きなデータ」）。
    /// ViewModel は IDatasetSource だけを使う（原則 III）ので、偽の入口に差し替えて確かめる。
    /// </summary>
    [TestFixture]
    public class MainViewModelImportTests
    {
        private sealed class FakeSource : IDatasetSource
        {
            private readonly Func<CancellationToken, ImportResult> _load;

            public FakeSource(Func<CancellationToken, ImportResult> load) => _load = load;

            public Task<ImportResult> LoadAsync(IProgress<double>? progress, CancellationToken cancellationToken) =>
                Task.Run(() => _load(cancellationToken), cancellationToken);
        }

        private sealed class FakeMessages : IMessageService
        {
            public List<(string File, IReadOnlyList<string> Lines, int Total)> ImportErrors { get; } = new List<(string, IReadOnlyList<string>, int)>();

            public List<(string Title, string Message)> Messages { get; } = new List<(string, string)>();

            public void ShowImportErrors(string fileName, IReadOnlyList<string> messages, int totalCount) => ImportErrors.Add((fileName, messages, totalCount));

            public void ShowMessage(string title, string message) => Messages.Add((title, message));
        }

        private static MainViewModel Create(Func<string, IDatasetSource> factory, FakeMessages messages) =>
            new MainViewModel(AnalysisModuleRegistry.Discover(typeof(MainViewModel).Assembly), sourceFactory: factory, messages: messages);

        private static Dataset TwoColumns(string name, string? header = null)
        {
            var headers = header == null ? Array.Empty<string>() : new[] { header };
            return new Dataset(Guid.NewGuid(), name, SourceFormat.TwoColumn, headers, new[]
            {
                Column.FromDecimals(0, header == null ? null : "機械位置[TASK0_AX1]", ColumnRole.Unknown(), new[] { 1.0, 2, 3 }),
                Column.FromDecimals(1, header == null ? null : "機械位置[TASK0_AX2]", ColumnRole.Unknown(), new[] { 4.0, 5, 6 }),
            });
        }

        [Test]
        public async Task Success_AddsAndSelectsDatasetAndShowsPreview()
        {
            var messages = new FakeMessages();
            var main = Create(_ => new FakeSource(_ => ImportResult.Success(TwoColumns("a.csv", "機械位置[TASK0_AX1] , 機械位置[TASK0_AX2]"))), messages);

            bool ok = await main.OpenCsvAsync(@"C:\data\a.csv");

            Assert.That(ok, Is.True);
            Assert.That(main.Datasets.Items.Single().DisplayName, Is.EqualTo("a.csv"));
            Assert.That(main.Datasets.Selected, Is.SameAs(main.Datasets.Items.Single()));
            Assert.That(main.Preview, Is.Not.Null, "読み込んだら X-Y の軌跡を、どの解析よりも先に見られる（FR-010）");
            Assert.That(main.Preview!.Chart.Series.Single().X, Is.EqualTo(new[] { 1.0, 2, 3 }));
            Assert.That(main.Preview.ColumnNames, Is.EqualTo(new[] { "機械位置[TASK0_AX1]", "機械位置[TASK0_AX2]" }), "説明行は訳さずにそのまま（FR-002、FR-046）");
            Assert.That(main.IsImporting, Is.False);
        }

        [Test]
        public async Task NoHeader_ColumnsGetNumberedNames()
        {
            var main = Create(_ => new FakeSource(_ => ImportResult.Success(TwoColumns("b.csv"))), new FakeMessages());

            await main.OpenCsvAsync("b.csv");

            Assert.That(main.Preview!.ColumnNames, Is.EqualTo(new[] { string.Format(Strings.Column_Unnamed, 1), string.Format(Strings.Column_Unnamed, 2) }));
        }

        [Test]
        public async Task Failure_ShowsErrorsWithLinesAndDoesNotAddData()
        {
            var messages = new FakeMessages();
            var errors = new[]
            {
                new ImportError(ImportErrorKind.MissingValue, 12, 2),
                new ImportError(ImportErrorKind.EmptyLine, 20),
            };
            var main = Create(_ => new FakeSource(_ => ImportResult.Failure(errors, 150)), messages);

            bool ok = await main.OpenCsvAsync(@"C:\data\bad.csv");

            Assert.That(ok, Is.False);
            Assert.That(main.Datasets.Items, Is.Empty, "欠けのあるファイルは読み込まない（FR-009）");
            var shown = messages.ImportErrors.Single();
            Assert.That(shown.File, Is.EqualTo("bad.csv"));
            Assert.That(shown.Total, Is.EqualTo(150));
            Assert.That(shown.Lines, Is.EqualTo(new[]
            {
                string.Format(Strings.Import_Error_MissingValue, 12, 2),
                string.Format(Strings.Import_Error_EmptyLine, 20),
                string.Format(Strings.Import_ErrorMore, 148),
            }));
        }

        [Test]
        public async Task OutOfMemory_IsReportedAndAppKeepsRunning()
        {
            var messages = new FakeMessages();
            var main = Create(_ => new FakeSource(_ => throw new OutOfMemoryException()), messages);

            bool ok = await main.OpenCsvAsync("huge.csv");

            Assert.That(ok, Is.False);
            Assert.That(messages.Messages.Single().Message, Is.EqualTo(Strings.Import_OutOfMemory));
            Assert.That(main.IsImporting, Is.False);
        }

        [Test]
        public async Task Cancel_StopsImportWithoutMessage()
        {
            var messages = new FakeMessages();
            using var started = new ManualResetEventSlim(false);
            var main = Create(_ => new FakeSource(ct =>
            {
                started.Set();
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    Thread.Sleep(5);
                }
            }), messages);

            var task = main.OpenCsvAsync("slow.csv");
            started.Wait(TimeSpan.FromSeconds(5));
            main.CancelImportCommand.Execute(null);
            bool ok = await task;

            Assert.That(ok, Is.False);
            Assert.That(main.Datasets.Items, Is.Empty);
            Assert.That(messages.Messages, Is.Empty);
            Assert.That(messages.ImportErrors, Is.Empty);
            Assert.That(main.IsImporting, Is.False);
        }

        [Test]
        public async Task RealCsvImporter_IsUsedByDefault()
        {
            var main = new MainViewModel(AnalysisModuleRegistry.Discover(typeof(MainViewModel).Assembly), messages: new FakeMessages());

            bool ok = await main.OpenCsvAsync(Support.RepoPaths.Sample("linsmpl1.csv"));

            Assert.That(ok, Is.True);
            Assert.That(main.Datasets.Items.Single().PointCount, Is.EqualTo(1743));
        }
    }
}
