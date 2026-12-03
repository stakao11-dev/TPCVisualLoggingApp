using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TpcVisualLogging.Persistence.UserSettings;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.ViewModels.Scales
{
    /// <summary>
    /// 帯の「目盛」（T090、T094。FR-036〜FR-038、User Story 4）。軸ごとの最小・最大の数値の入力、自動に戻す、保存した目盛。
    /// 目盛は解析の <see cref="ScaleState"/> にあり、比べるときは共有される（FR-033）。マウスで変えた範囲も、ここの数値に出る。
    /// </summary>
    public sealed class ScaleEditorViewModel : ObservableObject
    {
        private readonly AnalysisViewModelBase _owner;

        public ScaleEditorViewModel(AnalysisViewModelBase owner, SavedScalesViewModel? savedScales)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
            Axes = owner.ScaleAxisDefinitions.Select(d => new ScaleAxisEditor(owner, d.Key, d.Label)).ToList();
            SavedScales = savedScales;
            ResetCommand = new RelayCommand(() => _owner.Scale.ResetAxes());
        }

        /// <summary>軸ごとの最小・最大の入力欄（例: 直線精度の軸別は、横軸 1 つと縦軸 3 つ。FR-036）。</summary>
        public IReadOnlyList<ScaleAxisEditor> Axes { get; }

        /// <summary>「自動に戻す」（すべての軸を自動にする。偏差スケールは残す）。</summary>
        public IRelayCommand ResetCommand { get; }

        /// <summary>名前を付けて保存した目盛（FR-037）。保存先がなければ null。</summary>
        public SavedScalesViewModel? SavedScales { get; }

        /// <summary>目盛が変わったとき（マウス、呼び出し、比べる相手との共有）に、入力欄を今の値に合わせる。</summary>
        internal void Refresh()
        {
            foreach (var axis in Axes)
            {
                axis.Refresh();
            }
        }
    }

    /// <summary>1 つの軸の最小・最大の入力欄。両方を空にすると自動。最小より大きい最大を入れると、その範囲にする。</summary>
    public sealed class ScaleAxisEditor : ObservableObject
    {
        private readonly AnalysisViewModelBase _owner;
        private string _minText = string.Empty;
        private string _maxText = string.Empty;
        private bool _hasError;
        private bool _applying;

        internal ScaleAxisEditor(AnalysisViewModelBase owner, string key, string label)
        {
            _owner = owner;
            Key = key;
            Label = label;
            Refresh();
        }

        /// <summary>目盛の軸の名前（AutomationId の Scale.&lt;軸の名前&gt;.Min / .Max）。</summary>
        public string Key { get; }

        /// <summary>画面に出す軸の名前。</summary>
        public string Label { get; }

        public string MinText
        {
            get => _minText;
            set
            {
                if (SetProperty(ref _minText, value ?? string.Empty))
                {
                    Apply();
                }
            }
        }

        public string MaxText
        {
            get => _maxText;
            set
            {
                if (SetProperty(ref _maxText, value ?? string.Empty))
                {
                    Apply();
                }
            }
        }

        /// <summary>入力欄が数値でない、または最小が最大以上（そのときは目盛を変えない）。</summary>
        public bool HasError
        {
            get => _hasError;
            private set => SetProperty(ref _hasError, value);
        }

        internal void Refresh()
        {
            if (_applying)
            {
                return;
            }

            var range = _owner.Scale.Get(Key);
            SetProperty(ref _minText, range.HasValue ? Text.FormatNumber(range.Value.Min) : string.Empty, nameof(MinText));
            SetProperty(ref _maxText, range.HasValue ? Text.FormatNumber(range.Value.Max) : string.Empty, nameof(MaxText));
            HasError = false;
        }

        private void Apply()
        {
            string min = _minText.Trim();
            string max = _maxText.Trim();
            if (min.Length == 0 && max.Length == 0)
            {
                HasError = false;
                Set(null);
                return;
            }

            double a = min.Length == 0 ? double.NaN : Text.ParseNumber(min);
            double b = max.Length == 0 ? double.NaN : Text.ParseNumber(max);
            bool bad = (min.Length > 0 && !IsFinite(a)) || (max.Length > 0 && !IsFinite(b)) ||
                       (IsFinite(a) && IsFinite(b) && !(a < b));
            HasError = bad;
            if (!bad && IsFinite(a) && IsFinite(b))
            {
                Set(new AxisRange(a, b));
            }

            // 片方だけ入れた途中は、誤りにせず待つ
        }

        private void Set(AxisRange? range)
        {
            _applying = true;
            try
            {
                _owner.Scale.Set(Key, range);
            }
            finally
            {
                _applying = false;
            }
        }

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
    }

    /// <summary>
    /// 名前を付けて保存した目盛（T092。FR-037）。同じ種類の解析の目盛だけを並べ、呼び出すと今の目盛に写す。
    /// 同じ名前で保存するときは、上書きするかを確かめる（contracts/user-settings.md）。
    /// </summary>
    public sealed class SavedScalesViewModel : ObservableObject
    {
        private readonly SavedScaleStore _store;
        private readonly string _analysisKind;
        private readonly Func<ScaleState> _target;
        private readonly IConfirmService? _confirm;
        private IReadOnlyList<string> _names = Array.Empty<string>();
        private string? _selectedName;
        private string _newName = string.Empty;
        private string _notice = string.Empty;

        public SavedScalesViewModel(SavedScaleStore store, string analysisKind, Func<ScaleState> target, IConfirmService? confirm)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _analysisKind = analysisKind ?? throw new ArgumentNullException(nameof(analysisKind));
            _target = target ?? throw new ArgumentNullException(nameof(target));
            _confirm = confirm;
            SaveCommand = new RelayCommand(Save);
            LoadCommand = new RelayCommand(Load);
            Reload();
        }

        /// <summary>この解析の種類で保存した目盛の名前。</summary>
        public IReadOnlyList<string> Names
        {
            get => _names;
            private set => SetProperty(ref _names, value);
        }

        /// <summary>呼び出す目盛の名前。</summary>
        public string? SelectedName
        {
            get => _selectedName;
            set => SetProperty(ref _selectedName, value);
        }

        /// <summary>保存するときの名前。</summary>
        public string NewName
        {
            get => _newName;
            set => SetProperty(ref _newName, value ?? string.Empty);
        }

        /// <summary>知らせ（保存した目盛のファイルが壊れていて、空で始めたときなど）。</summary>
        public string Notice
        {
            get => _notice;
            private set => SetProperty(ref _notice, value);
        }

        public IRelayCommand SaveCommand { get; }

        public IRelayCommand LoadCommand { get; }

        private void Reload()
        {
            var result = _store.Load();
            if (result.RecoveredFromBrokenFile)
            {
                Notice = Text.Format("Scale_FileRecovered", _store.FilePath + ".bak");
            }

            Names = result.Scales.Where(s => s.AnalysisKind == _analysisKind).Select(s => s.Name).OrderBy(n => n, StringComparer.CurrentCulture).ToList();
        }

        private void Save()
        {
            string name = _newName.Trim();
            if (name.Length == 0)
            {
                return;
            }

            if (_store.Exists(_analysisKind, name) &&
                _confirm != null &&
                !_confirm.Confirm(Text.Get("Scale_OverwriteTitle"), Text.Format("Scale_OverwriteMessage", name)))
            {
                return;
            }

            _store.Upsert(new SavedScale(name, _analysisKind, ScaleDocumentConverter.ToDocument(_target())));
            Reload();
            SelectedName = name;
        }

        private void Load()
        {
            if (_selectedName == null)
            {
                return;
            }

            var saved = _store.Load().Scales.FirstOrDefault(s => s.AnalysisKind == _analysisKind && s.Name == _selectedName);
            if (saved != null)
            {
                ScaleDocumentConverter.ApplyTo(_target(), saved.Scale);
            }
        }
    }

    /// <summary>画面の目盛（<see cref="ScaleState"/>）とファイルの形（<see cref="ScaleDocument"/>）を写し合う。</summary>
    public static class ScaleDocumentConverter
    {
        public static ScaleDocument ToDocument(ScaleState scale)
        {
            var axes = scale.Ranges.ToDictionary(
                kv => kv.Key,
                kv => kv.Value.HasValue ? new AxisRangeDocument(kv.Value.Value.Min, kv.Value.Value.Max) : null);
            return new ScaleDocument(axes, scale.DeviationScale, scale.IndexAxis.ToString());
        }

        /// <summary>ファイルの目盛を、今の目盛に写す（書いていない軸は自動、偏差スケールは書いてあれば変える）。</summary>
        public static void ApplyTo(ScaleState scale, ScaleDocument document)
        {
            var temp = new ScaleState();
            temp.SetRanges(document.Axes.Select(kv => new KeyValuePair<string, AxisRange?>(
                kv.Key,
                kv.Value != null && kv.Value.Min < kv.Value.Max ? new AxisRange(kv.Value.Min, kv.Value.Max) : (AxisRange?)null)));
            temp.DeviationScale = document.DeviationScale is double d && d > 0 ? d : scale.DeviationScale;
            if (document.IndexAxis != null && Enum.TryParse(document.IndexAxis, out IndexAxisMode mode))
            {
                temp.IndexAxis = mode;
            }
            else
            {
                temp.IndexAxis = scale.IndexAxis;
            }

            scale.CopyFrom(temp);
        }
    }
}
