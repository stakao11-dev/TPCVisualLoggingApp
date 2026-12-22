using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TpcVisualLogging.Localization;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>
    /// 開いている解析のタブ 1 つ。データはタブのもので、1 つのタブは 1 つのデータだけを持つ（ADR-016、ADR-018）。
    /// 比べるときは、同じ解析のほかのタブを相手に選ぶ（FR-032）。1 つのタブは 1 つの比べる組にだけ入れる。
    /// </summary>
    public sealed class AnalysisTabViewModel : ObservableObject, ILayoutMemory
    {
        private readonly AnalysisHostViewModel? _host;
        private ComparisonState? _comparison;
        private AnalysisTabViewModel? _partner;
        private AnalysisTabViewModel? _comparedBy;
        private string _compareNotice = string.Empty;
        private ScaleState _watchedScale;
        private string? _lastSavedSnapshot;
        private bool _isDirty;

        /// <param name="id">解析の Id（状態のファイルから開くときはファイルの Id。省略すると新しい Id）。</param>
        public AnalysisTabViewModel(IAnalysisModule module, AnalysisViewModelBase viewModel, AnalysisHostViewModel? host = null, Guid? id = null)
        {
            Module = module ?? throw new ArgumentNullException(nameof(module));
            ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _host = host;
            Id = id ?? Guid.NewGuid();
            ViewModel.PropertyChanged += OnViewModelPropertyChanged;
            _watchedScale = ViewModel.Scale;
            _watchedScale.Changed += OnStateChanged;
            StopComparingCommand = new RelayCommand(StopComparing, () => IsComparing);
            MarkSaved();
        }

        public Guid Id { get; }

        /// <summary>
        /// このタブの目盛。比べる相手になっている間は、主の目盛を使っているので、比べる前の自分の目盛（やめたら戻る目盛）を返す（ADR-018）。
        /// </summary>
        public ScaleState OwnScale => _comparedBy?.Comparison?.SecondaryOwnScale ?? ViewModel.Scale;

        /// <summary>
        /// 解析の中の変更があるか（入力欄、計算に使った設定、目盛、比べる組み合わせ、解析に使う列。FR-039a、data-model §3 の IsDirty）。
        /// 最後に保存した（開いた）ときの状態と今の状態を比べて決めるので、元の値に戻すと変更なしになる。
        /// </summary>
        public bool IsDirty
        {
            get => _isDirty;
            private set => SetProperty(ref _isDirty, value);
        }

        /// <summary>今の状態を「保存した」状態にする（保存したとき、開いたとき）。<paramref name="snapshot"/> は保存した時点の状態。</summary>
        public void MarkSaved(string? snapshot = null)
        {
            _lastSavedSnapshot = snapshot ?? Shell.WorkspaceMapper.Snapshot(this);
            UpdateDirty();
        }

        /// <summary>今の状態を比べるための文字（data-model §3 の LastSavedSnapshot と比べる）。</summary>
        public string Snapshot() => Shell.WorkspaceMapper.Snapshot(this);

        private void UpdateDirty()
        {
            string? current;
            try
            {
                current = Shell.WorkspaceMapper.Snapshot(this);
            }
            catch (Exception)
            {
                // 比べにくいときは、変更ありのまま（安全側。data-model §3）
                current = null;
            }

            IsDirty = current == null || !string.Equals(current, _lastSavedSnapshot, StringComparison.Ordinal);
        }

        private void OnStateChanged(object? sender, EventArgs e) => UpdateDirty();

        /// <summary>並べるときの左右の境界の位置（MVP の確認 #22）。</summary>
        public IDictionary<string, double[]> SplitLayout { get; } = new Dictionary<string, double[]>();

        /// <summary>タブの画面（左右の並び）にはグラフを直に置かないので、使わない（グラフの最大化は解析の側で持つ。ADR-020）。</summary>
        public string? MaximizedChart { get; set; }

        public IAnalysisModule Module { get; }

        /// <summary>解析の ViewModel。タブを切り替えても作り直さない（FR-014）。</summary>
        public AnalysisViewModelBase ViewModel { get; }

        /// <summary>
        /// タブの見出し（解析の名前と、読み込んだデータのファイル名。ADR-016）。
        /// 比べているときは相手のファイル名を添える（例: 「サーボ応答精度 - a.csv ⇔ b.csv」。FR-032）。
        /// </summary>
        public string Header
        {
            get
            {
                string name = Strings.ResourceManager.GetString(Module.DisplayNameKey, CultureInfo.CurrentUICulture) ?? Module.DisplayNameKey;
                if (ViewModel.Dataset == null)
                {
                    return name;
                }

                string header = name + " - " + ViewModel.Dataset.SourceFileName;
                if (_partner?.ViewModel.Dataset is { } partnerData)
                {
                    header += " ⇔ " + partnerData.SourceFileName;
                }

                return header;
            }
        }

        /// <summary>
        /// タブの見出しに出す文字。保存していない変更があれば「*」を付ける（MVP の確認 #35）。
        /// 比べる相手の一覧や確認の画面には、印のない <see cref="Header"/> を使う。
        /// </summary>
        public string DisplayHeader => IsDirty ? Header + " *" : Header;

        private string? _filePath;

        /// <summary>
        /// この解析の上書き保存の先（data-model の AnalysisInstance.FilePath。MVP の確認 #36）。
        /// 解析ごとのファイルから開いてできたタブ（比べる組なら主のタブ）か、解析ごとのファイルに保存したタブが持つ。
        /// </summary>
        public string? FilePath
        {
            get => _filePath;
            internal set => SetProperty(ref _filePath, value);
        }

        protected override void OnPropertyChanged(PropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.PropertyName == nameof(Header) || e.PropertyName == nameof(IsDirty))
            {
                OnPropertyChanged(nameof(DisplayHeader));
            }
        }

        /// <summary>このタブが主の、比べる組（比べていなければ null）。</summary>
        public ComparisonState? Comparison
        {
            get => _comparison;
            private set
            {
                if (SetProperty(ref _comparison, value))
                {
                    OnPropertyChanged(nameof(IsComparing));
                    OnPropertyChanged(nameof(BandViewModel));
                    OnPropertyChanged(nameof(Header));
                    StopComparingCommand.NotifyCanExecuteChanged();
                    UpdateDirty();

                    // 相手のタブの目盛の見方（自分の目盛か、主の目盛か）も、ここで決まる
                    _partner?.UpdateDirty();
                }
            }
        }

        /// <summary>このタブが主として比べているか。</summary>
        public bool IsComparing => _comparison != null;

        /// <summary>比べている相手のタブ（このタブが主のとき）。</summary>
        public AnalysisTabViewModel? Partner => _partner;

        /// <summary>このタブがほかのタブの比べる相手になっているときの、主のタブ（data-model §3 の ComparedBy）。</summary>
        public AnalysisTabViewModel? ComparedBy
        {
            get => _comparedBy;
            private set => SetProperty(ref _comparedBy, value);
        }

        /// <summary>帯に出す解析（比べていなければこのタブ、比べていれば「左／右」で選んだほう。FR-034）。</summary>
        public AnalysisViewModelBase BandViewModel => _comparison?.BandViewModel ?? ViewModel;

        /// <summary>
        /// 比べる相手の候補（FR-032、ADR-018）。同じ解析で、データを読み込んでいて、どの組にも入っていないほかのタブ。
        /// このタブにデータがないとき、このタブがすでに組に入っているときは空。
        /// </summary>
        public IReadOnlyList<AnalysisTabViewModel> PartnerCandidates =>
            _host == null || !ViewModel.HasData || _comparison != null || _comparedBy != null
                ? Array.Empty<AnalysisTabViewModel>()
                : _host.Tabs.Where(IsPossiblePartner).ToList();

        /// <summary>比べる相手の候補がない（同じ解析のほかのタブで CSV を開くよう知らせる。spec の Edge Cases）。</summary>
        public bool HasNoPartnerCandidates => ViewModel.HasData && _comparison == null && _comparedBy == null && PartnerCandidates.Count == 0;

        /// <summary>比べる相手のタブ。選ぶと比べ始める（1 回の操作。SC-006）。比べていなければ null。</summary>
        public AnalysisTabViewModel? SelectedPartner
        {
            get => _partner;
            set
            {
                if (value == null || ReferenceEquals(value, _partner))
                {
                    return;
                }

                StartComparison(value);
            }
        }

        /// <summary>比べるのをやめた理由などの知らせ（相手のタブを閉じた、データを置き換えた。FR-032）。</summary>
        public string CompareNotice
        {
            get => _compareNotice;
            private set => SetProperty(ref _compareNotice, value);
        }

        /// <summary>「比べるのをやめる」（主の解析の画面に戻る。User Story 3 の受け入れ条件 7）。</summary>
        public IRelayCommand StopComparingCommand { get; }

        /// <summary>
        /// ほかのタブを相手に比べ始める（FR-032、ADR-018）。相手は候補の中のタブでなければならない。
        /// </summary>
        public ComparisonState StartComparison(AnalysisTabViewModel partner)
        {
            if (partner == null)
            {
                throw new ArgumentNullException(nameof(partner));
            }

            if (!PartnerCandidates.Contains(partner))
            {
                throw new InvalidOperationException("比べる相手にできないタブ（同じ解析で、データがあり、どの組にも入っていないほかのタブだけ）。");
            }

            var comparison = new ComparisonState(ViewModel, partner.ViewModel);
            comparison.PropertyChanged += OnComparisonPropertyChanged;
            comparison.SecondaryDatasetReplaced += OnPartnerDatasetReplaced;
            _partner = partner;
            partner.ComparedBy = this;
            CompareNotice = string.Empty;
            Comparison = comparison;
            OnPropertyChanged(nameof(Partner));
            OnPropertyChanged(nameof(SelectedPartner));
            _host?.RefreshPartnerCandidates();
            return comparison;
        }

        /// <summary>比べるのをやめる。主の解析と目盛はそのまま残り、相手のタブは比べる前の目盛に戻る。</summary>
        public void StopComparing() => Stop(null);

        /// <summary>候補が変わったことを画面に知らせる（タブの出入り、データの読み込み、組の出入りのとき）。</summary>
        internal void RefreshPartnerCandidates()
        {
            OnPropertyChanged(nameof(PartnerCandidates));
            OnPropertyChanged(nameof(HasNoPartnerCandidates));
        }

        /// <summary>相手のタブが閉じられた。</summary>
        internal void OnPartnerClosed(AnalysisTabViewModel partner)
        {
            if (ReferenceEquals(partner, _partner))
            {
                Stop(Text.Format("Compare_PartnerClosed", partner.ViewModel.Dataset?.SourceFileName ?? string.Empty));
            }
        }

        private void Stop(string? notice)
        {
            var comparison = _comparison;
            if (comparison == null)
            {
                return;
            }

            comparison.PropertyChanged -= OnComparisonPropertyChanged;
            comparison.SecondaryDatasetReplaced -= OnPartnerDatasetReplaced;
            comparison.Dispose();
            if (_partner != null)
            {
                _partner.ComparedBy = null;
                _partner.OnPropertyChanged(nameof(Header));
            }

            _partner = null;
            Comparison = null;
            CompareNotice = notice ?? string.Empty;
            OnPropertyChanged(nameof(Partner));
            OnPropertyChanged(nameof(SelectedPartner));
            _host?.RefreshPartnerCandidates();
        }

        private bool IsPossiblePartner(AnalysisTabViewModel other) =>
            !ReferenceEquals(other, this) &&
            other.Module.Id == Module.Id &&
            other.ViewModel.HasData &&
            other._comparison == null &&
            other._comparedBy == null;

        private void OnPartnerDatasetReplaced(object? sender, EventArgs e)
        {
            string name = _partner?.ViewModel.Dataset?.SourceFileName ?? string.Empty;
            Stop(Text.Format("Compare_PartnerReplaced", name));
        }

        private void OnComparisonPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ComparisonState.BandViewModel))
            {
                OnPropertyChanged(nameof(BandViewModel));
            }

            // 比べ方とずらし量は、主のタブの解析の中の変更（FR-039a）
            UpdateDirty();
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AnalysisViewModelBase.Dataset))
            {
                OnPropertyChanged(nameof(Header));
                _comparedBy?.OnPropertyChanged(nameof(Header));
                _host?.RefreshPartnerCandidates();
            }

            if (e.PropertyName == nameof(AnalysisViewModelBase.Scale) && !ReferenceEquals(_watchedScale, ViewModel.Scale))
            {
                _watchedScale.Changed -= OnStateChanged;
                _watchedScale = ViewModel.Scale;
                _watchedScale.Changed += OnStateChanged;
            }

            UpdateDirty();
        }
    }

    /// <summary>
    /// 解析のタブ（ADR-008 の案 E、ADR-016。中央に 1 つの解析を広く出し、タブで切り替える。FR-011、FR-012）。
    /// 違う解析を並べて出す機能は持たない。比べる組は、同じ解析の 2 つのタブで作る（ADR-018）。
    /// </summary>
    public sealed class AnalysisHostViewModel : ObservableObject
    {
        private AnalysisTabViewModel? _selectedTab;

        public AnalysisHostViewModel()
        {
            Tabs.CollectionChanged += (_, __) =>
            {
                OnPropertyChanged(nameof(HasNoTabs));
                RefreshPartnerCandidates();
            };
        }

        public ObservableCollection<AnalysisTabViewModel> Tabs { get; } = new ObservableCollection<AnalysisTabViewModel>();

        public AnalysisTabViewModel? SelectedTab
        {
            get => _selectedTab;
            set => SetProperty(ref _selectedTab, value);
        }

        /// <summary>タブが 1 つもないか（最初の画面を出す。ADR-016）。</summary>
        public bool HasNoTabs => Tabs.Count == 0;

        /// <summary>解析の空のタブを作り、そのタブを選ぶ（データはあとでタブに読み込む。ADR-016）。</summary>
        public AnalysisTabViewModel Open(IAnalysisModule module, Func<DateTime>? clock = null)
        {
            var tab = Create(module, clock);
            Tabs.Add(tab);
            SelectedTab = tab;
            return tab;
        }

        /// <summary>
        /// タブを作るが、まだ並べない（状態のファイルから開くとき、すべてのタブを戻せたことを確かめてから <see cref="Add"/> で並べる）。
        /// </summary>
        public AnalysisTabViewModel Create(IAnalysisModule module, Func<DateTime>? clock = null, Guid? id = null)
        {
            var vm = module.CreateViewModel(new AnalysisContext(null, clock));
            return new AnalysisTabViewModel(module, vm, this, id);
        }

        /// <summary><see cref="Create"/> で作ったタブを並べる（選ばない）。</summary>
        public void Add(AnalysisTabViewModel tab)
        {
            if (tab == null)
            {
                throw new ArgumentNullException(nameof(tab));
            }

            Tabs.Add(tab);
        }

        /// <summary>すべてのタブを閉じる（作業全体のファイルを開いて、今の作業を置き換えるとき）。</summary>
        public void CloseAll()
        {
            foreach (var tab in Tabs.ToList())
            {
                Close(tab);
            }
        }

        /// <summary>
        /// タブを閉じる。比べている主のタブなら比べるのをやめ（相手は比べる前の目盛に戻る）、
        /// 比べる相手のタブなら、主のタブで比べるのをやめて知らせる（FR-032）。
        /// </summary>
        public void Close(AnalysisTabViewModel tab)
        {
            int index = Tabs.IndexOf(tab);
            if (index < 0)
            {
                return;
            }

            tab.StopComparing();
            tab.ComparedBy?.OnPartnerClosed(tab);

            Tabs.RemoveAt(index);
            if (ReferenceEquals(SelectedTab, tab))
            {
                SelectedTab = Tabs.Count == 0 ? null : Tabs[Math.Min(index, Tabs.Count - 1)];
            }
        }

        /// <summary>すべてのタブの、比べる相手の候補を画面に知らせ直す。</summary>
        internal void RefreshPartnerCandidates()
        {
            foreach (var tab in Tabs)
            {
                tab.RefreshPartnerCandidates();
            }
        }
    }
}
