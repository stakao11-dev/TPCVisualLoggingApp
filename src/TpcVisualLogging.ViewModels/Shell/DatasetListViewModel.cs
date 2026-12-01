using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using TpcVisualLogging.Data;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>
    /// 画面の左のデータの一覧（FR-011）。データはファイル名で示し、同じ名前があれば ` (2)` などを添える（spec の Edge Cases）。
    /// </summary>
    public sealed class DatasetListViewModel : ObservableObject
    {
        private Dataset? _selected;

        public ObservableCollection<Dataset> Items { get; } = new ObservableCollection<Dataset>();

        public Dataset? Selected
        {
            get => _selected;
            set => SetProperty(ref _selected, value);
        }

        /// <summary>一覧に加える。表示の名前が重なれば番号を添える。</summary>
        public void Add(Dataset dataset)
        {
            if (dataset == null)
            {
                throw new ArgumentNullException(nameof(dataset));
            }

            dataset.DisplayName = UniqueName(dataset.SourceFileName);
            Items.Add(dataset);
        }

        public void Remove(Dataset dataset)
        {
            Items.Remove(dataset);
            if (ReferenceEquals(Selected, dataset))
            {
                Selected = Items.FirstOrDefault();
            }
        }

        private string UniqueName(string name)
        {
            if (Items.All(d => d.DisplayName != name))
            {
                return name;
            }

            for (int n = 2; ; n++)
            {
                string candidate = string.Format(CultureInfo.InvariantCulture, "{0} ({1})", name, n);
                if (Items.All(d => d.DisplayName != candidate))
                {
                    return candidate;
                }
            }
        }
    }
}
