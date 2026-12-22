using System;
using System.Collections.Generic;
using System.Collections.Specialized;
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
using TpcVisualLogging.Persistence.StateFile;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>
    /// 主の窓の ViewModel（ADR-008、ADR-016）。解析を先に選んで空のタブを作り、そのタブに CSV を読み込む。
    /// データは <see cref="IDatasetSource"/> を通して作り、CSV の読み込みの型を直接使わない（原則 III）。
    /// 作業全体のファイル（.tpcvw）と解析ごとのファイル（.tpcva）の保存・開き直しと、保存していない変更の確認を持つ（US5。FR-039〜FR-041、FR-039a）。
    /// </summary>
    public sealed class MainViewModel : ObservableObject
    {
        private readonly Func<DateTime>? _clock;
        private readonly IFileDialogService? _dialogs;
        private readonly IMessageService? _messages;
        private readonly IConfirmService? _confirm;
        private readonly IUnsavedChangesService? _unsaved;
        private readonly Func<string, IDatasetSource> _sourceFactory;
        private readonly HashSet<AnalysisTabViewModel> _watchedTabs = new HashSet<AnalysisTabViewModel>();
        private CancellationTokenSource? _importCts;
        private bool _isImporting;
        private double _importProgress;
        private string _importingFileName = string.Empty;
        private bool _isWorkspaceDirty;
        private bool _restoring;
        private string? _workspaceFilePath;

        public MainViewModel(
            AnalysisModuleRegistry registry,
            IFileDialogService? dialogs = null,
            IMessageService? messages = null,
            Func<string, IDatasetSource>? sourceFactory = null,
            Func<DateTime>? clock = null,
            IConfirmService? confirm = null,
            IUnsavedChangesService? unsaved = null)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _dialogs = dialogs;
            _messages = messages;
            _confirm = confirm;
            _unsaved = unsaved;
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
            CancelImportCommand = new RelayCommand(() => _importCts?.Cancel());
            OpenWorkspaceCommand = new AsyncRelayCommand(() => OpenStateFileFromDialogAsync(StateFileKind.Workspace));
            OpenAnalysisFileCommand = new AsyncRelayCommand(() => OpenStateFileFromDialogAsync(StateFileKind.Analysis));
            SaveWorkspaceCommand = new AsyncRelayCommand(() => SaveWorkspaceInteractiveCoreAsync(askForName: false));
            SaveWorkspaceAsCommand = new AsyncRelayCommand(() => SaveWorkspaceInteractiveCoreAsync(askForName: true));
            SaveAnalysisCommand = new AsyncRelayCommand<AnalysisTabViewModel?>(t => SaveAnalysisInteractiveAsync(t, askForName: false), t => (t ?? Host.SelectedTab) != null);
            SaveAnalysisAsCommand = new AsyncRelayCommand<AnalysisTabViewModel?>(t => SaveAnalysisInteractiveAsync(t, askForName: true), t => (t ?? Host.SelectedTab) != null);
            Host.PropertyChanged += OnHostPropertyChanged;
            Host.Tabs.CollectionChanged += OnTabsChanged;
        }

        /// <summary>「作業全体のファイルを開く」（今の作業を置き換える。保存していない変更があれば先に確かめる）。</summary>
        public IAsyncRelayCommand OpenWorkspaceCommand { get; }

        /// <summary>「解析ごとのファイルを開く」（今の作業に加える）。</summary>
        public IAsyncRelayCommand OpenAnalysisFileCommand { get; }

        /// <summary>「作業全体を上書き保存」（Ctrl+S。名前がなければ名前を付けて保存と同じ。MVP の確認 #36）。</summary>
        public IAsyncRelayCommand SaveWorkspaceCommand { get; }

        /// <summary>「作業全体に名前を付けて保存」（Ctrl+Shift+S。いつも保存先を選ぶ）。</summary>
        public IAsyncRelayCommand SaveWorkspaceAsCommand { get; }

        /// <summary>
        /// 「この解析を上書き保存」。引数のタブ（なければ選んでいるタブ）を、そのタブの保存先に書く。保存先がなければ選ぶ（MVP の確認 #35、#36）。
        /// </summary>
        public IAsyncRelayCommand<AnalysisTabViewModel?> SaveAnalysisCommand { get; }

        /// <summary>「この解析に名前を付けて保存」。いつも保存先を選び、以後の上書き保存の先にする。</summary>
        public IAsyncRelayCommand<AnalysisTabViewModel?> SaveAnalysisAsCommand { get; }

        /// <summary>最後に保存・読み込みした作業全体のファイル（data-model §3 の FilePath）。上書き保存の先。</summary>
        public string? WorkspaceFilePath
        {
            get => _workspaceFilePath;
            private set
            {
                if (SetProperty(ref _workspaceFilePath, value))
                {
                    OnPropertyChanged(nameof(WindowTitle));
                }
            }
        }

        /// <summary>
        /// 窓のタイトル（MVP の確認 #36）。作業全体のファイルの名前（まだなければ「無題」）と、保存していない変更の「*」を、アプリの名前の前に出す。
        /// ファイルの名前がなく、変更もなければ、アプリの名前だけ。
        /// </summary>
        public string WindowTitle
        {
            get
            {
                bool unsaved = HasUnsavedChanges;
                if (_workspaceFilePath == null && !unsaved)
                {
                    return Strings.AppTitle;
                }

                string name = _workspaceFilePath == null ? Text.Get("WindowTitle_Untitled") : Path.GetFileName(_workspaceFilePath);
                return Text.Format("WindowTitle_Format", name, unsaved ? " *" : string.Empty, Strings.AppTitle);
            }
        }

        protected override void OnPropertyChanged(PropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.PropertyName == nameof(HasUnsavedChanges))
            {
                OnPropertyChanged(nameof(WindowTitle));
            }
        }

        /// <summary>
        /// 作業全体の変更があるか（解析のタブを開く・閉じる、タブにデータを読み込む・置き換える、列の役割の手直し）。
        /// 作業全体を保存したときだけ false に戻る（FR-039a、ADR-014）。
        /// </summary>
        public bool IsWorkspaceDirty
        {
            get => _isWorkspaceDirty;
            private set
            {
                if (SetProperty(ref _isWorkspaceDirty, value))
                {
                    OnPropertyChanged(nameof(HasUnsavedChanges));
                }
            }
        }

        /// <summary>保存していない変更があるか（作業全体の変更か、どれかの解析の中の変更）。閉じるとき・作業全体のファイルを開くときの確認に使う。</summary>
        public bool HasUnsavedChanges => _isWorkspaceDirty || Host.Tabs.Any(t => t.IsDirty);

        public AnalysisModuleRegistry Registry { get; }

        public AnalysisHostViewModel Host { get; } = new AnalysisHostViewModel();

        /// <summary>タブが 1 つもないか（最初の画面を出す。ADR-016）。</summary>
        public bool HasNoTabs => Host.HasNoTabs;

        /// <summary>「解析」メニューと最初の画面のボタンの項目（モジュールの一覧から作る。原則 III）。</summary>
        public IReadOnlyList<AnalysisMenuItemViewModel> AnalysisMenu { get; }

        public RelayCommand<AnalysisTabViewModel> CloseTabCommand { get; }

        /// <summary>「CSV を開く」（ファイルを選ぶ画面を出し、選んでいるタブに読み込む）。タブがなければ使えない。</summary>
        public IAsyncRelayCommand OpenCsvCommand { get; }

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

        private void OnHostPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AnalysisHostViewModel.HasNoTabs))
            {
                OnPropertyChanged(nameof(HasNoTabs));
            }
            else if (e.PropertyName == nameof(AnalysisHostViewModel.SelectedTab))
            {
                OpenCsvCommand.NotifyCanExecuteChanged();
                SaveAnalysisCommand.NotifyCanExecuteChanged();
                SaveAnalysisAsCommand.NotifyCanExecuteChanged();
            }
        }

        // ---- 保存していない変更（T106。FR-039a、data-model §3） ----

        private void OnTabsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            // 見張るタブを、並んでいるタブに合わせる
            foreach (var tab in _watchedTabs.Where(t => !Host.Tabs.Contains(t)).ToList())
            {
                tab.PropertyChanged -= OnTabPropertyChanged;
                tab.ViewModel.PropertyChanged -= OnTabViewModelPropertyChanged;
                tab.ViewModel.ColumnRolesEdited -= OnColumnRolesEdited;
                _watchedTabs.Remove(tab);
            }

            foreach (var tab in Host.Tabs.Where(t => !_watchedTabs.Contains(t)).ToList())
            {
                tab.PropertyChanged += OnTabPropertyChanged;
                tab.ViewModel.PropertyChanged += OnTabViewModelPropertyChanged;
                tab.ViewModel.ColumnRolesEdited += OnColumnRolesEdited;
                _watchedTabs.Add(tab);
            }

            // タブを開く・閉じるのは作業全体の変更
            MarkWorkspaceChanged();
            OnPropertyChanged(nameof(HasUnsavedChanges));
        }

        private void OnTabPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AnalysisTabViewModel.IsDirty))
            {
                OnPropertyChanged(nameof(HasUnsavedChanges));
            }
        }

        private void OnTabViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            // タブにデータを読み込む・置き換えるのは作業全体の変更
            if (e.PropertyName == nameof(AnalysisViewModelBase.Dataset))
            {
                MarkWorkspaceChanged();
            }
        }

        private void OnColumnRolesEdited(object? sender, EventArgs e) => MarkWorkspaceChanged();

        private void MarkWorkspaceChanged()
        {
            if (!_restoring)
            {
                IsWorkspaceDirty = true;
            }
        }

        /// <summary>
        /// 保存していない変更があれば確かめる（data-model §3「閉じるときの確認」）。続けてよければ true。
        /// 「保存して…」は作業全体のファイルに保存し、名前がなければ保存先を選ぶ。取り消し・失敗なら false。
        /// </summary>
        public async Task<bool> ConfirmUnsavedChangesAsync(UnsavedChangesPurpose purpose)
        {
            if (!HasUnsavedChanges || _unsaved == null)
            {
                return true;
            }

            var changes = new UnsavedChangesViewModel(purpose, UnsavedItems());
            switch (_unsaved.Ask(changes))
            {
                case UnsavedChangesChoice.Save:
                    return await SaveWorkspaceInteractiveCoreAsync(askForName: false).ConfigureAwait(true);
                case UnsavedChangesChoice.Discard:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>閉じる前の確認（主の窓の Closing から呼ぶ）。閉じてよければ true。</summary>
        public Task<bool> ConfirmCloseAsync() => ConfirmUnsavedChangesAsync(UnsavedChangesPurpose.Close);

        /// <summary>確認の画面に並べるもの（保存していない解析の「名前 - データのファイル名」と、作業全体の変更）。</summary>
        private IReadOnlyList<string> UnsavedItems()
        {
            var items = Host.Tabs.Where(t => t.IsDirty).Select(t => t.Header).ToList();
            if (_isWorkspaceDirty)
            {
                items.Add(Text.Get("Unsaved_WorkspaceChanges"));
            }

            return items;
        }

        // ---- 保存（T105。FR-039、contracts/state-file.md） ----

        /// <summary>作業全体を <paramref name="path"/> に保存する。保存できたら true、できなければ知らせて false。</summary>
        public async Task<bool> SaveWorkspaceAsync(string path)
        {
            var tabs = Host.Tabs.ToList();
            bool ok = await WriteAsync(path, StateFileKind.Workspace, tabs, Host.SelectedTab).ConfigureAwait(true);
            if (ok)
            {
                WorkspaceFilePath = path;
                IsWorkspaceDirty = false;
            }

            return ok;
        }

        /// <summary>
        /// 1 つの解析を解析ごとのファイルに保存する（比べている主のタブなら、相手の解析とデータも入れる。FR-039、ADR-018）。
        /// その解析の「解析の中の変更」の印だけを消し、保存したファイルをそのタブの上書き保存の先にする（MVP の確認 #36）。
        /// </summary>
        public async Task<bool> SaveAnalysisAsync(AnalysisTabViewModel tab, string path)
        {
            if (tab == null)
            {
                throw new ArgumentNullException(nameof(tab));
            }

            var tabs = WorkspaceMapper.TabsForAnalysisFile(tab);
            bool ok = await WriteAsync(path, StateFileKind.Analysis, tabs, tab, onlyMarkSaved: tab).ConfigureAwait(true);
            if (ok)
            {
                tab.FilePath = path;
            }

            return ok;
        }

        private async Task<bool> WriteAsync(string path, StateFileKind kind, IReadOnlyList<AnalysisTabViewModel> tabs, AnalysisTabViewModel? selected, AnalysisTabViewModel? onlyMarkSaved = null)
        {
            // 書く前の状態を「保存した」状態にする（書いている間に変えたものは、変更として残る）
            var snapshots = tabs.ToDictionary(t => t, t => t.Snapshot());
            var session = WorkspaceMapper.ToSession(tabs, selected);
            var datasets = WorkspaceMapper.DatasetsOf(tabs);
            var info = new StateFileWriteInfo(UiLanguage, new DateTimeOffset(Now()), AppVersion);
            try
            {
                await Task.Run(() => StateFileWriter.Write(path, kind, session, datasets, info)).ConfigureAwait(true);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException || e is System.Security.SecurityException)
            {
                _messages?.ShowMessage(Text.Get("StateFile_SaveFailed_Title"), Text.Format("StateFile_SaveFailed", Path.GetFileName(path), e.Message));
                return false;
            }

            foreach (var kv in snapshots)
            {
                if (onlyMarkSaved == null || ReferenceEquals(kv.Key, onlyMarkSaved))
                {
                    kv.Key.MarkSaved(kv.Value);
                }
            }

            OnPropertyChanged(nameof(HasUnsavedChanges));
            return true;
        }

        private DateTime Now() => _clock?.Invoke() ?? DateTime.Now;

        /// <summary>保存したときの画面の言語（manifest.json の uiLanguage。データの CSV の説明行の項目名の言語）。</summary>
        private static string UiLanguage =>
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja" ? "ja" : "en";

        private static string AppVersion => typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? string.Empty;

        /// <summary>
        /// 作業全体を保存する。上書き保存（<paramref name="askForName"/> が false）は、名前があればそこに書き、なければ保存先を選ぶ。
        /// 名前を付けて保存はいつも選ぶ（今のファイルがあれば、その場所と名前を初めに出す）。保存できたら true。
        /// </summary>
        private async Task<bool> SaveWorkspaceInteractiveCoreAsync(bool askForName)
        {
            string? path = askForName ? null : WorkspaceFilePath;
            if (path == null)
            {
                path = _dialogs?.PickStateFileToSave(StateFileKind.Workspace, WorkspaceFilePath ?? SuggestedWorkspaceName());
                if (path == null)
                {
                    return false;
                }
            }

            return await SaveWorkspaceAsync(path).ConfigureAwait(true);
        }

        private string SuggestedWorkspaceName()
        {
            var first = Host.Tabs.Select(t => t.ViewModel.Dataset).FirstOrDefault(d => d != null);
            string name = first == null ? "workspace" : Path.GetFileNameWithoutExtension(first.SourceFileName);
            return name + StateFileFormat.WorkspaceExtension;
        }

        /// <summary>
        /// 1 つの解析を保存する（引数がなければ選んでいるタブ）。上書き保存はタブの保存先に書き、なければ保存先を選ぶ。
        /// 名前を付けて保存はいつも選ぶ（今の保存先があれば、その場所と名前を初めに出す）。
        /// </summary>
        private async Task SaveAnalysisInteractiveAsync(AnalysisTabViewModel? tab, bool askForName)
        {
            tab ??= Host.SelectedTab;
            if (tab == null)
            {
                return;
            }

            string? path = askForName ? null : tab.FilePath;
            if (path == null)
            {
                path = _dialogs?.PickStateFileToSave(StateFileKind.Analysis, tab.FilePath ?? SuggestedAnalysisName(tab));
                if (path == null)
                {
                    return;
                }
            }

            await SaveAnalysisAsync(tab, path).ConfigureAwait(true);
        }

        private static string SuggestedAnalysisName(AnalysisTabViewModel tab)
        {
            string baseName = tab.ViewModel.Dataset == null
                ? tab.Module.Id
                : Path.GetFileNameWithoutExtension(tab.ViewModel.Dataset.SourceFileName) + "_" + tab.Module.Id;
            return baseName + StateFileFormat.AnalysisExtension;
        }

        // ---- 開く（T105。FR-039、FR-040、contracts/state-file.md） ----

        private async Task OpenStateFileFromDialogAsync(StateFileKind kind)
        {
            string? path = _dialogs?.PickStateFileToOpen(kind);
            if (path != null)
            {
                await OpenStateFileAsync(path).ConfigureAwait(true);
            }
        }

        /// <summary>
        /// 状態のファイルを開く。中の kind に従い、作業全体のファイルなら今の作業を置き換え（保存していない変更があれば先に確かめる）、
        /// 解析ごとのファイルなら今の作業に加える。壊れたファイルは開かずに理由を知らせる。開いたら true。
        /// </summary>
        public async Task<bool> OpenStateFileAsync(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("ファイルを指定する。", nameof(path));
            }

            string fileName = Path.GetFileName(path);
            var file = await Task.Run(() => StateFileReader.Read(path)).ConfigureAwait(true);
            if (!file.IsSuccess)
            {
                ShowOpenFailed(fileName, ErrorText(file));
                return false;
            }

            var notices = new List<string>();
            if (file.IsNewerVersion)
            {
                notices.Add(Text.Get("StateFile_NewerVersion"));
            }

            var byExtension = StateFileFormat.KindFromExtension(path);
            if (byExtension.HasValue && byExtension.Value != file.Kind)
            {
                notices.Add(Text.Format("StateFile_KindMismatch", fileName, Text.Get("StateFile_Kind_" + file.Kind)));
            }

            bool replace = file.Kind == StateFileKind.Workspace;
            if (replace && !await ConfirmUnsavedChangesAsync(UnsavedChangesPurpose.OpenWorkspace).ConfigureAwait(true))
            {
                return false;
            }

            IReadOnlyList<(AnalysisTabViewModel Tab, AnalysisDocument Doc)> created;
            _restoring = true;
            try
            {
                var takenTabs = new HashSet<Guid>(replace ? Enumerable.Empty<Guid>() : Host.Tabs.Select(t => t.Id));
                var takenData = new HashSet<Guid>(replace
                    ? Enumerable.Empty<Guid>()
                    : Host.Tabs.Select(t => t.ViewModel.Dataset).Where(d => d != null).Select(d => d!.Id));
                try
                {
                    created = await WorkspaceMapper.CreateTabsAsync(file, Registry, Host, _clock, takenTabs, takenData, notices).ConfigureAwait(true);
                }
                catch (StateFileFormatException)
                {
                    ShowOpenFailed(fileName, Text.Get("StateFile_Error_InvalidSession"));
                    return false;
                }

                if (replace)
                {
                    Host.CloseAll();
                }

                foreach (var (tab, _) in created)
                {
                    Host.Add(tab);
                }

                WorkspaceMapper.RestoreComparisons(created, notices);

                // 保存したときに選んでいた解析（解析ごとのファイルでは、保存した主のタブ）
                var saved = created.FirstOrDefault(c => string.Equals(c.Doc.Id, file.Session.SelectedAnalysisId, StringComparison.OrdinalIgnoreCase)).Tab;
                var selected = replace ? saved : null;
                selected ??= created.Count > 0 ? created[0].Tab : null;

                // 解析ごとのファイルから開いた主のタブは、そのファイルに上書き保存する。一緒に入っていた比べる相手のタブは保存先を持たない（MVP の確認 #36）
                if (!replace && (saved ?? (created.Count > 0 ? created[0].Tab : null)) is { } primary)
                {
                    primary.FilePath = path;
                }
                if (selected != null)
                {
                    Host.SelectedTab = selected;
                }
                else if (replace)
                {
                    Host.SelectedTab = null;
                }

                foreach (var (tab, _) in created)
                {
                    tab.MarkSaved();
                }
            }
            finally
            {
                _restoring = false;
            }

            if (replace)
            {
                WorkspaceFilePath = path;
                IsWorkspaceDirty = false;
            }
            else
            {
                // 今の作業にタブが加わったのは、作業全体の変更
                IsWorkspaceDirty = true;
            }

            OnPropertyChanged(nameof(HasUnsavedChanges));
            if (notices.Count > 0)
            {
                _messages?.ShowMessage(Text.Get("StateFile_Notice_Title"), Text.Format("StateFile_Notice", fileName) + Environment.NewLine + string.Join(Environment.NewLine, notices));
            }

            return true;
        }

        private void ShowOpenFailed(string fileName, string reason) =>
            _messages?.ShowMessage(Text.Get("StateFile_OpenFailed_Title"), Text.Format("StateFile_OpenFailed", fileName) + Environment.NewLine + reason);

        private static string ErrorText(StateFileReadResult file) =>
            Text.Format("StateFile_Error_" + file.Error, file.Detail);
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
