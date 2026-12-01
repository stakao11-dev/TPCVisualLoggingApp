using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TpcVisualLogging.Data;
using TpcVisualLogging.Localization;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>
    /// 主の窓の ViewModel（ADR-008。左にデータの一覧、中央に解析のタブ）。
    /// CSV を開くコマンドは US1（T059）、保存と開き直しは US5 で足す。
    /// </summary>
    public sealed class MainViewModel : ObservableObject
    {
        private readonly Func<DateTime>? _clock;

        public MainViewModel(AnalysisModuleRegistry registry, Func<DateTime>? clock = null)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _clock = clock;
            AnalysisMenu = registry.Modules.Select(m => new AnalysisMenuItemViewModel(this, m)).ToList();
            CloseDatasetCommand = new RelayCommand<Dataset>(d =>
            {
                if (d != null)
                {
                    CloseDataset(d);
                }
            });
            CloseTabCommand = new RelayCommand<AnalysisTabViewModel>(t =>
            {
                if (t != null)
                {
                    Host.Close(t);
                }
            });
        }

        public AnalysisModuleRegistry Registry { get; }

        public DatasetListViewModel Datasets { get; } = new DatasetListViewModel();

        public AnalysisHostViewModel Host { get; } = new AnalysisHostViewModel();

        /// <summary>「解析」メニューの項目（モジュールの一覧から作る。原則 III）。</summary>
        public IReadOnlyList<AnalysisMenuItemViewModel> AnalysisMenu { get; }

        public RelayCommand<Dataset> CloseDatasetCommand { get; }

        public RelayCommand<AnalysisTabViewModel> CloseTabCommand { get; }

        /// <summary>選んでいるデータで、解析を開く（FR-012）。データを選んでいなければ null。</summary>
        public AnalysisTabViewModel? OpenAnalysis(string moduleId)
        {
            var module = Registry.Find(moduleId) ?? throw new ArgumentException($"解析が見つからない: {moduleId}", nameof(moduleId));
            var dataset = Datasets.Selected;
            if (dataset == null)
            {
                return null;
            }

            return Host.Open(module, dataset, _clock);
        }

        /// <summary>データを一覧から閉じる。そのデータを使う解析のタブも閉じる（FR-011）。</summary>
        public void CloseDataset(Dataset dataset)
        {
            foreach (var tab in Host.Tabs.Where(t => ReferenceEquals(t.ViewModel.Dataset, dataset)).ToList())
            {
                Host.Close(tab);
            }

            Datasets.Remove(dataset);
        }
    }

    /// <summary>「解析」メニューの 1 項目。</summary>
    public sealed class AnalysisMenuItemViewModel
    {
        public AnalysisMenuItemViewModel(MainViewModel owner, IAnalysisModule module)
        {
            Module = module;
            OpenCommand = new RelayCommand(() => owner.OpenAnalysis(module.Id));
        }

        public IAnalysisModule Module { get; }

        public string Header => Strings.ResourceManager.GetString(Module.DisplayNameKey, CultureInfo.CurrentUICulture) ?? Module.DisplayNameKey;

        /// <summary>AutomationId（contracts/ui-automation.md の Analysis.Open.&lt;解析の Id&gt;）。</summary>
        public string AutomationId => "Analysis.Open." + Module.Id;

        public RelayCommand OpenCommand { get; }
    }
}
