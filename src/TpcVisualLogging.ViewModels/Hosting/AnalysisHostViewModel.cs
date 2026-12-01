using System;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using TpcVisualLogging.Data;
using TpcVisualLogging.Localization;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>開いている解析のタブ 1 つ。</summary>
    public sealed class AnalysisTabViewModel : ObservableObject
    {
        public AnalysisTabViewModel(IAnalysisModule module, AnalysisViewModelBase viewModel)
        {
            Module = module ?? throw new ArgumentNullException(nameof(module));
            ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        }

        public Guid Id { get; } = Guid.NewGuid();

        public IAnalysisModule Module { get; }

        /// <summary>解析の ViewModel。タブを切り替えても作り直さない（FR-014）。</summary>
        public AnalysisViewModelBase ViewModel { get; }

        /// <summary>タブの見出し（解析の名前とデータの名前）。</summary>
        public string Header =>
            (Strings.ResourceManager.GetString(Module.DisplayNameKey, CultureInfo.CurrentUICulture) ?? Module.DisplayNameKey) +
            " - " + ViewModel.Dataset.DisplayName;
    }

    /// <summary>
    /// 解析のタブ（ADR-008 の案 E。中央に 1 つの解析を広く出し、タブで切り替える。FR-012）。
    /// 違う解析を並べて出す機能は持たない。
    /// </summary>
    public sealed class AnalysisHostViewModel : ObservableObject
    {
        private AnalysisTabViewModel? _selectedTab;

        public ObservableCollection<AnalysisTabViewModel> Tabs { get; } = new ObservableCollection<AnalysisTabViewModel>();

        public AnalysisTabViewModel? SelectedTab
        {
            get => _selectedTab;
            set => SetProperty(ref _selectedTab, value);
        }

        /// <summary>データに対して解析を開き、そのタブを選ぶ。</summary>
        public AnalysisTabViewModel Open(IAnalysisModule module, Dataset dataset, Func<DateTime>? clock = null)
        {
            var vm = module.CreateViewModel(new AnalysisContext(dataset, clock));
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
