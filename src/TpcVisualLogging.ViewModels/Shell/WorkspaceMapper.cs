using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using TpcVisualLogging.Data;
using TpcVisualLogging.Persistence.StateFile;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.ViewModels.Shell
{
    /// <summary>
    /// 作業（解析のタブ）と状態のファイルの session.json の写し合い（T105。data-model §5、contracts/state-file.md）。
    /// 作業全体はすべてのタブ、解析ごとは 1 つのタブ（比べている主のタブなら相手のタブも）。
    /// 解析の結果は書かず、開いたら計算に使った設定で計算し直す。解析ごとの設定はモジュールが書く（原則 III。ここでは解析の名前で分けない）。
    /// </summary>
    public static class WorkspaceMapper
    {
        private const string Auto = "auto";

        /// <summary>保存するタブの、session.json（datasets は書く側が作る）。</summary>
        public static SessionDocument ToSession(IReadOnlyList<AnalysisTabViewModel> tabs, AnalysisTabViewModel? selected) => new SessionDocument
        {
            Analyses = tabs.Select(t => ToDocument(t, tabs, forSnapshot: false)).ToList(),
            SelectedAnalysisId = selected != null && tabs.Contains(selected) ? selected.Id.ToString() : tabs.FirstOrDefault()?.Id.ToString(),
        };

        /// <summary>保存するタブが使うデータ（1 回ずつ）。</summary>
        public static IReadOnlyList<Dataset> DatasetsOf(IEnumerable<AnalysisTabViewModel> tabs) =>
            tabs.Select(t => t.ViewModel.Dataset).Where(d => d != null).Select(d => d!).GroupBy(d => d.Id).Select(g => g.First()).ToList();

        /// <summary>
        /// 解析ごとのファイルに入れるタブ（そのタブと、比べている主のタブなら相手のタブ。FR-039、ADR-018）。
        /// </summary>
        public static IReadOnlyList<AnalysisTabViewModel> TabsForAnalysisFile(AnalysisTabViewModel tab) =>
            tab.IsComparing && tab.Partner != null ? new[] { tab, tab.Partner } : new[] { tab };

        /// <summary>
        /// 解析の中の変更を比べるための文字（data-model §3 の LastSavedSnapshot）。ファイルに書く項目のうち、
        /// 最後に計算した日時（同じ設定でもう一度計算しても変更にしない）を除いたもの。
        /// </summary>
        public static string Snapshot(AnalysisTabViewModel tab)
        {
            var doc = ToDocument(tab, null, forSnapshot: true);
            return JsonSerializer.Serialize(doc, StateFileFormat.JsonOptions);
        }

        /// <summary>1 つのタブ。<paramref name="saved"/> は一緒に保存するタブ（比べる相手が入っていなければ比べる組を書かない）。</summary>
        private static AnalysisDocument ToDocument(AnalysisTabViewModel tab, IReadOnlyList<AnalysisTabViewModel>? saved, bool forSnapshot)
        {
            var vm = tab.ViewModel;
            var settings = tab.Module.SaveSettings(vm);
            TargetDocument? primary = null;
            if (vm.Dataset != null)
            {
                var slots = vm.ColumnRequirement.Slots;
                var selected = ColumnsDocument(slots, vm.SelectedColumns);
                var applied = vm.AppliedColumns == null ? null : ColumnsDocument(slots, vm.AppliedColumns);
                primary = new TargetDocument
                {
                    DatasetId = vm.Dataset.Id.ToString(),
                    Columns = selected,
                    InputSettings = SettingsJson.Input(settings),
                    AppliedSettings = SettingsJson.Applied(settings),

                    // 選んでいる列と同じなら書かない（ないときは columns と同じとみなす）
                    AppliedColumns = applied != null && !SameColumns(applied, selected) ? applied : null,
                    LastAnalyzedAt = forSnapshot || !vm.LastAnalyzedAt.HasValue ? null : TargetDocument.FormatTime(vm.LastAnalyzedAt.Value),
                };
            }

            ComparisonDocument? comparison = null;
            if (tab.Comparison is ComparisonState c && tab.Partner is AnalysisTabViewModel partner && (saved == null || saved.Contains(partner)))
            {
                comparison = new ComparisonDocument
                {
                    SecondaryAnalysisId = partner.Id.ToString(),
                    Mode = c.Mode.ToString(),
                    Offsets = new OffsetsDocument { Primary = c.PrimaryOffset, Secondary = c.SecondaryOffset },
                };
            }

            return new AnalysisDocument
            {
                Id = forSnapshot ? null : tab.Id.ToString(),
                Kind = tab.Module.Id,
                Primary = primary,
                Comparison = comparison,
                Scale = ToDocument(tab.OwnScale),
            };
        }

        private static Dictionary<string, int?> ColumnsDocument(IReadOnlyList<string> slots, IReadOnlyList<int?> columns)
        {
            var d = new Dictionary<string, int?>(StringComparer.Ordinal);
            for (int i = 0; i < slots.Count; i++)
            {
                d[slots[i]] = i < columns.Count ? columns[i] : null;
            }

            return d;
        }

        private static bool SameColumns(Dictionary<string, int?> a, Dictionary<string, int?> b) =>
            a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value);

        /// <summary>目盛。範囲を決めていない軸は "auto"。偏差スケールは決めているときだけ、横軸の選び方は初めと違うときだけ書く。</summary>
        public static ScaleDocument ToDocument(ScaleState scale)
        {
            var axes = new SortedDictionary<string, AxisValueDocument>(StringComparer.Ordinal);
            foreach (var kv in scale.Ranges)
            {
                axes[kv.Key] = kv.Value is AxisRange r ? new AxisValueDocument { Min = r.Min, Max = r.Max } : AxisValueDocument.Auto;
            }

            return new ScaleDocument
            {
                Axes = new Dictionary<string, AxisValueDocument>(axes, StringComparer.Ordinal),
                DeviationScale = scale.DeviationScale,
                IndexAxis = scale.IndexAxis == IndexAxisMode.PointNumber ? null : scale.IndexAxis.ToString(),
            };
        }

        /// <summary>目盛を戻す。ない項目は既定（自動、横軸は点の番号）。偏差スケールは利用者が決めたものとして扱う（data-model §3）。</summary>
        public static ScaleState FromDocument(ScaleDocument? doc)
        {
            var scale = new ScaleState();
            if (doc == null)
            {
                return scale;
            }

            if (doc.Axes != null)
            {
                scale.SetRanges(doc.Axes.Select(kv => new KeyValuePair<string, AxisRange?>(
                    kv.Key,
                    kv.Value == null || kv.Value.IsAuto ? (AxisRange?)null : new AxisRange(kv.Value.Min!.Value, kv.Value.Max!.Value))));
            }

            if (doc.DeviationScale is double d && d > 0 && !double.IsInfinity(d))
            {
                scale.DeviationScale = d;
            }

            if (doc.IndexAxis != null && Enum.TryParse(doc.IndexAxis, out IndexAxisMode mode) && Enum.IsDefined(typeof(IndexAxisMode), mode))
            {
                scale.IndexAxis = mode;
            }

            return scale;
        }

        /// <summary>
        /// 読んだファイルから、まだ並べていないタブを作り、データと設定を戻して計算し直す（T105）。
        /// 戻せない（ファイルの中が合わない）ときは <see cref="StateFileFormatException"/>。知らない解析は飛ばして <paramref name="notices"/> に入れる。
        /// <paramref name="takenTabIds"/>・<paramref name="takenDatasetIds"/> と重なる Id は振り直す（解析ごとのファイルを今の作業に加えるとき）。
        /// </summary>
        public static async Task<IReadOnlyList<(AnalysisTabViewModel Tab, AnalysisDocument Doc)>> CreateTabsAsync(
            StateFileReadResult file,
            AnalysisModuleRegistry registry,
            AnalysisHostViewModel host,
            Func<DateTime>? clock,
            ISet<Guid> takenTabIds,
            ISet<Guid> takenDatasetIds,
            ICollection<string> notices)
        {
            var result = new List<(AnalysisTabViewModel, AnalysisDocument)>();
            var datasets = new Dictionary<string, Dataset>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in file.Datasets)
            {
                var d = kv.Value;
                if (takenDatasetIds.Contains(d.Id))
                {
                    d = WithNewId(d);
                }

                takenDatasetIds.Add(d.Id);
                datasets[kv.Key] = d;
            }

            foreach (var doc in file.Session.Analyses ?? new List<AnalysisDocument>())
            {
                var module = registry.Find(doc.Kind ?? string.Empty);
                if (module == null)
                {
                    notices.Add(Text.Format("StateFile_UnknownAnalysis", doc.Kind ?? string.Empty));
                    continue;
                }

                Guid id = Guid.TryParse(doc.Id, out var parsed) && !takenTabIds.Contains(parsed) ? parsed : Guid.NewGuid();
                takenTabIds.Add(id);
                var tab = host.Create(module, clock, id);
                await RestoreAsync(tab, doc, datasets).ConfigureAwait(true);
                result.Add((tab, doc));
            }

            return result;
        }

        private static async Task RestoreAsync(AnalysisTabViewModel tab, AnalysisDocument doc, IReadOnlyDictionary<string, Dataset> datasets)
        {
            var vm = tab.ViewModel;
            var target = doc.Primary;
            if (target != null)
            {
                vm.LoadDataset(datasets[target.DatasetId!]);
            }

            // 目盛を先に戻す（偏差スケールがなければ、このあと半径を入れたときに半径 ÷ 1000 が入る。FR-022）
            vm.Scale.CopyFrom(FromDocument(doc.Scale));

            try
            {
                tab.Module.LoadSettings(vm, SettingsElement(target));
                if (target != null)
                {
                    var slots = vm.ColumnRequirement.Slots;
                    vm.RestoreColumns(ColumnsFrom(slots, target.Columns, vm.SelectedColumns, vm.Dataset!));
                    var appliedColumns = target.AppliedColumns == null ? null : ColumnsFrom(slots, target.AppliedColumns, vm.SelectedColumns, vm.Dataset!);
                    await vm.RestoreAppliedAsync(appliedColumns, TargetDocument.ParseTime(target.LastAnalyzedAt)).ConfigureAwait(true);
                }
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is FormatException || e is JsonException)
            {
                throw new StateFileFormatException(e.Message, e);
            }
        }

        /// <summary>モジュールに渡す <c>{ inputSettings, appliedSettings }</c>。</summary>
        private static JsonElement SettingsElement(TargetDocument? target) =>
            SettingsJson.Build(
                w => CopyMembers(w, target?.InputSettings),
                target?.AppliedSettings is JsonElement a && a.ValueKind == JsonValueKind.Object ? w => CopyMembers(w, a) : (Action<Utf8JsonWriter>?)null);

        private static void CopyMembers(Utf8JsonWriter w, JsonElement? obj)
        {
            if (obj is JsonElement o && o.ValueKind == JsonValueKind.Object)
            {
                foreach (var p in o.EnumerateObject())
                {
                    p.WriteTo(w);
                }
            }
        }

        /// <summary>枠の名前 → 列の番号を、枠の並びにする。ない枠は今の選択のまま。番号が範囲の外なら壊れたファイル。</summary>
        private static int?[] ColumnsFrom(IReadOnlyList<string> slots, Dictionary<string, int?>? doc, IReadOnlyList<int?> current, Dataset dataset)
        {
            var result = new int?[slots.Count];
            for (int i = 0; i < slots.Count; i++)
            {
                if (doc != null && doc.TryGetValue(slots[i], out var index))
                {
                    if (index.HasValue && (index.Value < 0 || index.Value >= dataset.Columns.Count))
                    {
                        throw new StateFileFormatException("列の番号が範囲の外: " + slots[i]);
                    }

                    result[i] = index;
                }
                else
                {
                    result[i] = i < current.Count ? current[i] : null;
                }
            }

            return result;
        }

        /// <summary>
        /// 比べる組を戻す（タブを並べたあと）。相手がない、同じ解析でない、ほかの組に入っているときは戻さずに知らせる（contracts/state-file.md）。
        /// </summary>
        public static void RestoreComparisons(IReadOnlyList<(AnalysisTabViewModel Tab, AnalysisDocument Doc)> tabs, ICollection<string> notices)
        {
            var byFileId = new Dictionary<string, AnalysisTabViewModel>(StringComparer.OrdinalIgnoreCase);
            foreach (var (tab, doc) in tabs)
            {
                if (doc.Id != null)
                {
                    byFileId[doc.Id] = tab;
                }
            }

            foreach (var (tab, doc) in tabs)
            {
                var c = doc.Comparison;
                if (c == null)
                {
                    continue;
                }

                if (c.SecondaryAnalysisId == null ||
                    !byFileId.TryGetValue(c.SecondaryAnalysisId, out var partner) ||
                    !tab.PartnerCandidates.Contains(partner))
                {
                    notices.Add(Text.Format("StateFile_CompareNotRestored", tab.Header));
                    continue;
                }

                var comparison = tab.StartComparison(partner);
                if (string.Equals(c.Mode, nameof(CompareMode.SideBySide), StringComparison.Ordinal))
                {
                    comparison.Mode = CompareMode.SideBySide;
                }
                else if (string.Equals(c.Mode, nameof(CompareMode.Overlay), StringComparison.Ordinal))
                {
                    comparison.Mode = CompareMode.Overlay;
                }

                comparison.PrimaryOffsetText = Text.FormatNumber(c.Offsets?.Primary ?? 0);
                comparison.SecondaryOffsetText = Text.FormatNumber(c.Offsets?.Secondary ?? 0);
            }
        }

        private static Dataset WithNewId(Dataset d)
        {
            var copy = new Dataset(Guid.NewGuid(), d.SourceFileName, d.SourceFormat, d.HeaderLines, d.Columns);
            copy.DisplayName = d.DisplayName;
            return copy;
        }
    }

    /// <summary>状態のファイルの中が合わず、作業に戻せない（壊れたファイルとして扱う）。</summary>
    public sealed class StateFileFormatException : Exception
    {
        public StateFileFormatException(string message, Exception? inner = null)
            : base(message, inner)
        {
        }
    }
}
