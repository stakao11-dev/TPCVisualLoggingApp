using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TpcVisualLogging.Data;
using TpcVisualLogging.Localization;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>開いている解析のタブ 1 つ。データはタブのもの（ADR-016）。</summary>
    public sealed class AnalysisTabViewModel : ObservableObject
    {
        private ComparisonState? _comparison;

        public AnalysisTabViewModel(IAnalysisModule module, AnalysisViewModelBase viewModel)
        {
            Module = module ?? throw new ArgumentNullException(nameof(module));
            ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            ViewModel.PropertyChanged += OnViewModelPropertyChanged;
            StopComparingCommand = new RelayCommand(StopComparing, () => IsComparing);
        }

        /// <summary>比べているときの組み合わせ（FR-032。比べていなければ null）。</summary>
        public ComparisonState? Comparison
        {
            get => _comparison;
            private set
            {
                var old = _comparison;
                if (SetProperty(ref _comparison, value))
                {
                    old?.Dispose();
                    OnPropertyChanged(nameof(IsComparing));
                    StopComparingCommand.NotifyCanExecuteChanged();
                }
            }
        }

        /// <summary>比べているか。</summary>
        public bool IsComparing => _comparison != null;

        /// <summary>「比べるのをやめる」（主の解析の画面に戻る。User Story 3 の受け入れ条件 7）。</summary>
        public IRelayCommand StopComparingCommand { get; }

        /// <summary>
        /// 比べる相手のデータを入れる（FR-032。ADR-016 の「比べるデータを開く」）。
        /// 比べていなければ、同じモジュールで相手の解析を作って「並べる」で始める（ADR-008）。比べていれば、相手のデータを置き換える。
        /// </summary>
        public ComparisonState StartComparison(Dataset dataset)
        {
            if (dataset == null)
            {
                throw new ArgumentNullException(nameof(dataset));
            }

            if (_comparison != null)
            {
                _comparison.Secondary.LoadDataset(dataset);
                return _comparison;
            }

            var secondary = Module.CreateViewModel(new AnalysisContext(dataset, ViewModel.Context.Clock));
            Comparison = new ComparisonState(ViewModel, secondary);
            return Comparison;
        }

        /// <summary>比べるのをやめる。主の解析と目盛はそのまま残る。</summary>
        public void StopComparing() => Comparison = null;

        public Guid Id { get; } = Guid.NewGuid();

        public IAnalysisModule Module { get; }

        /// <summary>解析の ViewModel。タブを切り替えても作り直さない（FR-014）。</summary>
        public AnalysisViewModelBase ViewModel { get; }

        /// <summary>タブの見出し（解析の名前と、読み込んだデータのファイル名。ADR-016）。</summary>
        public string Header
        {
            get
            {
                string name = Strings.ResourceManager.GetString(Module.DisplayNameKey, CultureInfo.CurrentUICulture) ?? Module.DisplayNameKey;
                return ViewModel.Dataset == null ? name : name + " - " + ViewModel.Dataset.SourceFileName;
            }
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AnalysisViewModelBase.Dataset))
            {
                OnPropertyChanged(nameof(Header));
            }
        }
    }

    /// <summary>
    /// 解析のタブ（ADR-008 の案 E、ADR-016。中央に 1 つの解析を広く出し、タブで切り替える。FR-011、FR-012）。
    /// 違う解析を並べて出す機能は持たない。
    /// </summary>
    public sealed class AnalysisHostViewModel : ObservableObject
    {
        private AnalysisTabViewModel? _selectedTab;

        public AnalysisHostViewModel()
        {
            Tabs.CollectionChanged += (_, __) => OnPropertyChanged(nameof(HasNoTabs));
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
            var vm = module.CreateViewModel(new AnalysisContext(null, clock));
            var tab = new AnalysisTabViewModel(module, vm);
            Tabs.Add(tab);
            SelectedTab = tab;
            return tab;
        }

        public void Close(AnalysisTabViewModel tab)
        {
            int index = Tabs.IndexOf(tab);
            if (index < 0)
            {
                return;
            }

            Tabs.RemoveAt(index);
            if (ReferenceEquals(SelectedTab, tab))
            {
                SelectedTab = Tabs.Count == 0 ? null : Tabs[Math.Min(index, Tabs.Count - 1)];
            }
        }
    }
}
