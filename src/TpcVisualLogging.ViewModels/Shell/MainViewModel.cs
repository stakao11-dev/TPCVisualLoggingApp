using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;
using TpcVisualLogging.Localization;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>
    /// 主の窓の ViewModel（ADR-008、ADR-016）。解析を先に選んで空のタブを作り、そのタブに CSV を読み込む。
    /// データは <see cref="IDatasetSource"/> を通して作り、CSV の読み込みの型を直接使わない（原則 III）。
    /// 保存と開き直しは US5 で足す。
    /// </summary>
    public sealed class MainViewModel : ObservableObject
    {
        private readonly Func<DateTime>? _clock;
        private readonly IFileDialogService? _dialogs;
        private readonly IMessageService? _messages;
        private readonly IConfirmService? _confirm;
        private readonly Func<string, IDatasetSource> _sourceFactory;
        private CancellationTokenSource? _importCts;
        private bool _isImporting;
        private double _importProgress;
        private string _importingFileName = string.Empty;

        public MainViewModel(
            AnalysisModuleRegistry registry,
            IFileDialogService? dialogs = null,
            IMessageService? messages = null,
            Func<string, IDatasetSource>? sourceFactory = null,
            Func<DateTime>? clock = null,
            IConfirmService? confirm = null)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _dialogs = dialogs;
            _messages = messages;
            _confirm = confirm;
            _sourceFactory = sourceFactory ?? (path => new CsvImporter(path));
            _clock = clock;
            AnalysisMenu = registry.Modules.Select(m => new AnalysisMenuItemViewModel(this, m)).ToList();
            CloseTabCommand = new RelayCommand<AnalysisTabViewModel>(t =>
            {
                if (t != null)
                {
                    Host.Close(t);
                }
            });
            OpenCsvCommand = new AsyncRelayCommand(OpenCsvFromDialogAsync, () => Host.SelectedTab != null);
            OpenCompareCsvCommand = new AsyncRelayCommand(OpenCompareCsvFromDialogAsync, () => Host.SelectedTab != null);
            CancelImportCommand = new RelayCommand(() => _importCts?.Cancel());
            Host.PropertyChanged += OnHostPropertyChanged;
        }

        public AnalysisModuleRegistry Registry { get; }

        public AnalysisHostViewModel Host { get; } = new AnalysisHostViewModel();

        /// <summary>タブが 1 つもないか（最初の画面を出す。ADR-016）。</summary>
        public bool HasNoTabs => Host.HasNoTabs;

        /// <summary>「解析」メニューと最初の画面のボタンの項目（モジュールの一覧から作る。原則 III）。</summary>
        public IReadOnlyList<AnalysisMenuItemViewModel> AnalysisMenu { get; }

        public RelayCommand<AnalysisTabViewModel> CloseTabCommand { get; }

        /// <summary>「CSV を開く」（ファイルを選ぶ画面を出し、選んでいるタブに読み込む）。タブがなければ使えない。</summary>
        public IAsyncRelayCommand OpenCsvCommand { get; }

        /// <summary>「比べるデータを開く」（選んでいるタブの解析で、もう 1 つの CSV と比べる。FR-032、ADR-016）。</summary>
        public IAsyncRelayCommand OpenCompareCsvCommand { get; }

        /// <summary>読み込みを取り消す。</summary>
        public RelayCommand CancelImportCommand { get; }

        /// <summary>読み込み中か（進み具合を出し、取り消せる）。</summary>
        public bool IsImporting
        {
            get => _isImporting;
            private set => SetProperty(ref _isImporting, value);
        }

        /// <summary>読み込みの進み具合（0〜1）。</summary>
        public double ImportProgress
        {
            get => _importProgress;
            private set => SetProperty(ref _importProgress, value);
        }

        /// <summary>読み込み中の文（「〜を読み込んでいます」）。</summary>
        public string ImportingText => Text.Format("Import_Reading", _importingFileName);

        /// <summary>解析を選び、その解析の空のタブを作る（ADR-016、FR-011）。</summary>
        public AnalysisTabViewModel OpenAnalysis(string moduleId)
        {
            var module = Registry.Find(moduleId) ?? throw new ArgumentException($"解析が見つからない: {moduleId}", nameof(moduleId));
            return Host.Open(module, _clock);
        }

        /// <summary>
        /// 選んでいるタブに CSV を読み込む。読み込めたら true（FR-001、FR-009、FR-012）。
        /// タブにデータがあれば、置き換える前に確かめる。読み込めなかったときは、タブのデータは前のまま。
        /// </summary>
        public async Task<bool> OpenCsvAsync(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("ファイルを指定する。", nameof(path));
            }

            var tab = Host.SelectedTab;
            if (tab == null)
            {
                return false;
            }

            string fileName = Path.GetFileName(path);
            if (tab.ViewModel.HasData &&
                _confirm != null &&
                !_confirm.Confirm(Text.Get("Replace_Title"), Text.Format("Replace_Message", fileName)))
            {
                return false;
            }

            var dataset = await ImportAsync(path, fileName).ConfigureAwait(true);
            if (dataset == null)
            {
                return false;
            }

            tab.ViewModel.LoadDataset(dataset);
            return true;
        }

        /// <summary>
        /// 選んでいるタブの解析で、比べるデータとして CSV を読み込む。読み込めたら true（FR-032、ADR-016）。
        /// タブにまだデータがなければ使えない。比べている途中なら、相手のデータを置き換える前に確かめる。
        /// </summary>
        public async Task<bool> OpenCompareCsvAsync(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("ファイルを指定する。", nameof(path));
            }

            var tab = Host.SelectedTab;
            if (tab == null || !tab.ViewModel.HasData)
            {
                return false;
            }

            string fileName = Path.GetFileName(path);
            if (tab.Comparison != null &&
                _confirm != null &&
                !_confirm.Confirm(Text.Get("Replace_Title"), Text.Format("Compare_ReplaceMessage", fileName)))
            {
                return false;
            }

            var dataset = await ImportAsync(path, fileName).ConfigureAwait(true);
            if (dataset == null)
            {
                return false;
            }

            tab.StartComparison(dataset);
            return true;
        }

        /// <summary>CSV を読み込む。読み込めなければ理由を知らせて null（FR-009）。</summary>
        private async Task<Dataset?> ImportAsync(string path, string fileName)
        {
            _importCts?.Cancel();
            var cts = new CancellationTokenSource();
            _importCts = cts;
            _importingFileName = fileName;
            OnPropertyChanged(nameof(ImportingText));
            ImportProgress = 0;
            IsImporting = true;
            try
            {
                var progress = new Progress<double>(p => ImportProgress = p);
                var result = await _sourceFactory(path).LoadAsync(progress, cts.Token).ConfigureAwait(true);
                if (!result.IsSuccess)
                {
                    var lines = result.Errors.Select(ImportErrorText).ToList();
                    if (result.TotalErrorCount > lines.Count)
                    {
                        lines.Add(Text.Format("Import_ErrorMore", result.TotalErrorCount - lines.Count));
                    }

                    _messages?.ShowImportErrors(fileName, lines, result.TotalErrorCount);
                    return null;
                }

                return result.Dataset;
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                return null;
            }
            catch (OutOfMemoryException)
            {
                // メモリが足りないときは、黙って止まらずに知らせる（spec の Edge Cases）
                _messages?.ShowMessage(Text.Get("Import_Failed_Title"), Text.Get("Import_OutOfMemory"));
                return null;
            }
            finally
            {
                if (ReferenceEquals(_importCts, cts))
                {
                    IsImporting = false;
                    _importCts = null;
                }

                cts.Dispose();
            }
        }

        private static string ImportErrorText(ImportError e) =>
            Text.Format("Import_Error_" + e.Kind, e.LineNumber, e.ColumnNumber ?? 0);

        private async Task OpenCsvFromDialogAsync()
        {
            if (Host.SelectedTab == null)
            {
                return;
            }

            string? path = _dialogs?.PickCsvToOpen();
            if (path != null)
            {
                await OpenCsvAsync(path).ConfigureAwait(true);
            }
        }

        private async Task OpenCompareCsvFromDialogAsync()
        {
            if (Host.SelectedTab?.ViewModel.HasData != true)
            {
                return;
            }

            string? path = _dialogs?.PickCsvToOpen();
            if (path != null)
            {
                await OpenCompareCsvAsync(path).ConfigureAwait(true);
            }
        }

        private void OnHostPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AnalysisHostViewModel.HasNoTabs))
            {
                OnPropertyChanged(nameof(HasNoTabs));
            }
            else if (e.PropertyName == nameof(AnalysisHostViewModel.SelectedTab))
            {
                OpenCsvCommand.NotifyCanExecuteChanged();
                OpenCompareCsvCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>「解析」メニューと最初の画面のボタンの 1 項目。</summary>
    public sealed class AnalysisMenuItemViewModel
    {
        public AnalysisMenuItemViewModel(MainViewModel owner, IAnalysisModule module)
        {
            Module = module;
            OpenCommand = new RelayCommand(() => owner.OpenAnalysis(module.Id));
        }

        public IAnalysisModule Module { get; }

        public string Header => Strings.ResourceManager.GetString(Module.DisplayNameKey, CultureInfo.CurrentUICulture) ?? Module.DisplayNameKey;

        /// <summary>メニューの AutomationId（contracts/ui-automation.md の Analysis.Open.&lt;解析の Id&gt;）。</summary>
        public string AutomationId => "Analysis.Open." + Module.Id;

        /// <summary>最初の画面のボタンの AutomationId（StartPage.Open.&lt;解析の Id&gt;）。</summary>
        public string StartAutomationId => "StartPage.Open." + Module.Id;

        public RelayCommand OpenCommand { get; }
    }
}
