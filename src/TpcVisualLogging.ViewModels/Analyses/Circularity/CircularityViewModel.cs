using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Text.Json;
using System.Threading;
using CommunityToolkit.Mvvm.Input;
using TpcVisualLogging.Analysis.Circularity;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.ViewModels.Analyses.Circularity
{
    /// <summary>
    /// 真円精度の ViewModel（T057、T161。FR-022〜FR-027、ADR-019）。
    /// 半径・中心・偏差スケールは帯の「解析の設定」の並びで入れる。半径と中心は「解析」で計算し直し、
    /// 偏差スケールは変えたらすぐ、ずれの拡大だけを描き直す（計算し直さない。値は目盛 <see cref="ScaleState.DeviationScale"/> に持つ）。
    /// </summary>
    public sealed class CircularityViewModel : AnalysisViewModel<CircularitySettings, CircularityResult>
    {
        public const string AxisX = "X";
        public const string AxisY = "Y";

        /// <summary>偏差スケールの初期値は半径をこれで割った値（FR-022。説明書の例の 半径 50000 → 50 と同じ）。</summary>
        public const double DeviationScalePerRadius = 1000;

        private static readonly CircularityCalculator Calculator = new CircularityCalculator();

        private string _radiusText = string.Empty;
        private string _centerXText = string.Empty;
        private string _centerYText = string.Empty;
        private string _deviationScaleText = string.Empty;
        private IReadOnlyList<string> _deviationScaleMessages = Array.Empty<string>();

        public CircularityViewModel(AnalysisContext context, ColumnRequirement columns)
            : base(context, CircularityModule.ModuleId, columns)
        {
            FitDeviationScaleCommand = new RelayCommand(FitDeviationScale, () => HasApplied);
        }

        public string RadiusText
        {
            get => _radiusText;
            set
            {
                if (SetProperty(ref _radiusText, value ?? string.Empty))
                {
                    OnInputChanged();

                    // 利用者がまだ偏差スケールを決めていなければ、半径 ÷ 1000 を入れる（半径が空なら空。FR-022）
                    double r = Text.ParseNumber(_radiusText);
                    Scale.SuggestDeviationScale(r > 0 && !double.IsInfinity(r) ? r / DeviationScalePerRadius : (double?)null);
                }
            }
        }

        public string CenterXText
        {
            get => _centerXText;
            set
            {
                if (SetProperty(ref _centerXText, value ?? string.Empty))
                {
                    OnInputChanged();
                }
            }
        }

        public string CenterYText
        {
            get => _centerYText;
            set
            {
                if (SetProperty(ref _centerYText, value ?? string.Empty))
                {
                    OnInputChanged();
                }
            }
        }

        /// <summary>X-Y の軌跡を、最初に「解析」を押すまで出す（中心・半径の見当をつけるため。FR-010）。</summary>
        protected override bool ShowsLocusPreview => true;

        /// <summary>
        /// 偏差スケールの入力欄（解析の設定の並び。0 より大きい値だけを使う。FR-022、FR-027）。
        /// 空にすると、まだ決めていないのと同じ扱い（次に半径を変えたら半径 ÷ 1000 を入れる）。
        /// </summary>
        public string DeviationScaleText
        {
            get => _deviationScaleText;
            set
            {
                if (!SetProperty(ref _deviationScaleText, value ?? string.Empty))
                {
                    return;
                }

                if (_deviationScaleText.Trim().Length == 0)
                {
                    DeviationScaleMessages = Array.Empty<string>();
                    Scale.ClearDeviationScale();
                    return;
                }

                double scale = Text.ParseNumber(_deviationScaleText);
                var errors = CircularityCalculator.ValidateScale(scale);
                DeviationScaleMessages = errors.Select(Text.ErrorMessage).ToList();
                if (errors.Count == 0)
                {
                    Scale.DeviationScale = scale;
                }
            }
        }

        /// <summary>偏差スケールの入力の誤り。</summary>
        public IReadOnlyList<string> DeviationScaleMessages
        {
            get => _deviationScaleMessages;
            private set => SetProperty(ref _deviationScaleMessages, value);
        }

        /// <summary>
        /// 偏差スケールの「データに合わせる」（FR-022、ADR-019）。すべての点のずれ |r − R| の最大値を 1・2・5 の刻みで切り上げた値にする
        /// （すべての点が破線の内側に入る最小の値）。比べているときは、2 つのデータの両方が収まる値（目盛は共通）。
        /// まだ「解析」を押していなければ押せない（計算の結果のずれを使う）。押したときだけ変え、計算し直さない。
        /// </summary>
        public IRelayCommand FitDeviationScaleCommand { get; }

        private void FitDeviationScale()
        {
            double max = MaxDeviation(this);
            if (ComparePartner is CircularityViewModel partner)
            {
                max = Math.Max(max, MaxDeviation(partner));
            }

            double fitted = ScaleState.CeilTo125(max);
            if (fitted > 0)
            {
                Scale.DeviationScale = fitted;
            }
        }

        /// <summary>計算に使った半径からの、すべての点のずれ |r − R| の最大値（まだ計算していなければ 0）。</summary>
        private static double MaxDeviation(CircularityViewModel vm)
        {
            if (vm.AppliedSettings == null || vm.Result == null)
            {
                return 0;
            }

            double radius = vm.AppliedSettings.Radius;
            double max = 0;
            foreach (double d in vm.Result.Distance)
            {
                double dev = Math.Abs(d - radius);
                if (dev > max)
                {
                    max = dev;
                }
            }

            return max;
        }

        protected override void OnPropertyChanged(PropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.PropertyName == nameof(HasApplied))
            {
                FitDeviationScaleCommand?.NotifyCanExecuteChanged();
            }
        }

        /// <summary>
        /// 偏差スケールがマウス（Ctrl + ホイール）、「データに合わせる」、半径からの初期値、比べる相手との共有で変わったら、入力欄を合わせる。
        /// </summary>
        protected override void OnScaleStateChanged()
        {
            if (Scale.DeviationScale is double d)
            {
                if (!d.Equals(Text.ParseNumber(_deviationScaleText)))
                {
                    SetProperty(ref _deviationScaleText, Text.FormatNumber(d), nameof(DeviationScaleText));
                    DeviationScaleMessages = Array.Empty<string>();
                }
            }
            else if (!Scale.IsDeviationScaleUserSet && _deviationScaleText.Length > 0)
            {
                SetProperty(ref _deviationScaleText, string.Empty, nameof(DeviationScaleText));
                DeviationScaleMessages = Array.Empty<string>();
            }
        }

        /// <summary>描くときの偏差スケール。空なら計算に使った半径 ÷ 1000。</summary>
        private double DrawingDeviationScale(double appliedRadius) => Scale.DeviationScale ?? (appliedRadius / DeviationScalePerRadius);

        protected override CircularitySettings CaptureInputSettings() =>
            new CircularitySettings(Text.ParseNumber(RadiusText), Text.ParseNumber(CenterXText), Text.ParseNumber(CenterYText));

        protected override IReadOnlyList<SettingsError> Validate(CircularitySettings settings, AnalysisInput input) => Calculator.Validate(settings, input);

        protected override CircularityResult Calculate(CircularitySettings settings, AnalysisInput input, CancellationToken cancellationToken) =>
            Calculator.Calculate(settings, input, cancellationToken);

        protected override ParityNotes GetParityNotes(CircularityResult result) => result.Notes;

        protected override IReadOnlyList<ChartModel> BuildCharts(CircularitySettings applied, CircularityResult result)
        {
            double r = applied.Radius;
            double scale = DrawingDeviationScale(r);
            var (ix, iy) = CircularityCalculator.IdealCircle(r);
            var (innerX, innerY) = CircularityCalculator.IdealCircle(r - (r / 12));
            var (outerX, outerY) = CircularityCalculator.IdealCircle(r + (r / 12));
            var (sx, sy) = CircularityCalculator.ScaledPositions(result, r, scale);
            int startCount = Math.Min(result.StartRangeCount, sx.Length);

            var series = new List<ChartSeries>
            {
                new ChartSeries(Text.Get("Circle_IdealCircle"), ix, iy, SeriesStyle.Line, 3),
                new ChartSeries(Text.Format("Circle_IdealMinus", scale), innerX, innerY, SeriesStyle.DashedLine, 7),
                new ChartSeries(Text.Format("Circle_IdealPlus", scale), outerX, outerY, SeriesStyle.DashedLine, 7),
                new ChartSeries(Text.Get("Circle_Data"), sx, sy, SeriesStyle.Points, 0, markerSize: 2),
                new ChartSeries(Text.Get("Circle_Start30"), sx.Take(startCount).ToArray(), sy.Take(startCount).ToArray(), SeriesStyle.Points, 1, markerSize: 4),
                new ChartSeries(Text.Get("Circle_StartPoint"), sx.Take(1).ToArray(), sy.Take(1).ToArray(), SeriesStyle.OpenCircle, 1, markerSize: 10),
            };

            // 初めは中心から ±7R/6（FR-026）。目盛を決めたらその範囲
            var initial = new AxisRange(-(r * 7 / 6), r * 7 / 6);
            return new[]
            {
                new ChartModel(
                    "Main",
                    BuildTitle("Analysis_Circularity"),
                    new ChartAxis("X", Scale.Get(AxisX), scaleKey: AxisX, showTickLabels: false, defaultRange: initial),
                    new ChartAxis("Y", Scale.Get(AxisY), scaleKey: AxisY, showTickLabels: false, defaultRange: initial),
                    series,
                    equalAspect: true,
                    appliedSettingsText: Text.Format("Circle_AppliedSettings", r, applied.CenterX, applied.CenterY, scale),
                    scaleText: BuildScaleText((AxisX, "X", (AxisRange?)initial), (AxisY, "Y", (AxisRange?)initial))),
            };
        }

        /// <summary>計算に使った半径が同じときだけ重ねられる（中心は違ってよい。FR-032）。どちらかがまだ計算していなければ重ねられる。</summary>
        public override bool CanOverlayWith(AnalysisViewModelBase other, out string reason)
        {
            reason = string.Empty;
            if (other is CircularityViewModel o && AppliedSettings != null && o.AppliedSettings != null &&
                !AppliedSettings.Radius.Equals(o.AppliedSettings.Radius))
            {
                reason = Text.Format("Compare_RadiusDiffers", AppliedSettings.Radius, o.AppliedSettings.Radius);
                return false;
            }

            return true;
        }

        /// <summary>
        /// 重ねたグラフ（User Story 3 の受け入れ条件 5）。理想円と破線の円は 1 組だけ。ずれ・開始 30° の範囲・スタート点はデータごとに色を変える。
        /// </summary>
        protected override IReadOnlyList<ChartModel> BuildOverlay(CircularitySettings applied, CircularityResult result,
            AnalysisViewModel<CircularitySettings, CircularityResult> other, CircularitySettings otherApplied, CircularityResult otherResult)
        {
            double r = applied.Radius;
            double scale = DrawingDeviationScale(r);
            var (ix, iy) = CircularityCalculator.IdealCircle(r);
            var (innerX, innerY) = CircularityCalculator.IdealCircle(r - (r / 12));
            var (outerX, outerY) = CircularityCalculator.IdealCircle(r + (r / 12));
            var series = new List<ChartSeries>
            {
                new ChartSeries(Text.Get("Circle_IdealCircle"), ix, iy, SeriesStyle.Line, 3),
                new ChartSeries(Text.Format("Circle_IdealMinus", scale), innerX, innerY, SeriesStyle.DashedLine, 7),
                new ChartSeries(Text.Format("Circle_IdealPlus", scale), outerX, outerY, SeriesStyle.DashedLine, 7),
            };

            void AddData(AnalysisViewModelBase owner, CircularityResult res, double radius, int dataColor, int startColor)
            {
                var (sx, sy) = CircularityCalculator.ScaledPositions(res, radius, scale);
                int startCount = Math.Min(res.StartRangeCount, sx.Length);
                series.Add(new ChartSeries(OverlaySeriesName(owner, Text.Get("Circle_Data")), sx, sy, SeriesStyle.Points, dataColor, markerSize: 2));
                series.Add(new ChartSeries(OverlaySeriesName(owner, Text.Get("Circle_Start30")), sx.Take(startCount).ToArray(), sy.Take(startCount).ToArray(), SeriesStyle.Points, startColor, markerSize: 4));
                series.Add(new ChartSeries(OverlaySeriesName(owner, Text.Get("Circle_StartPoint")), sx.Take(1).ToArray(), sy.Take(1).ToArray(), SeriesStyle.OpenCircle, startColor, markerSize: 10));
            }

            AddData(this, result, r, 0, 1);
            AddData(other, otherResult, otherApplied.Radius, 2, 4);

            var initial = new AxisRange(-(r * 7 / 6), r * 7 / 6);
            string appliedText =
                OverlaySeriesName(this, Text.Format("Circle_AppliedSettings", r, applied.CenterX, applied.CenterY, scale)) + "\n" +
                OverlaySeriesName(other, Text.Format("Circle_AppliedSettings", otherApplied.Radius, otherApplied.CenterX, otherApplied.CenterY, scale));
            return new[]
            {
                new ChartModel(
                    "Main",
                    BuildOverlayTitle("Analysis_Circularity", other),
                    new ChartAxis("X", Scale.Get(AxisX), scaleKey: AxisX, showTickLabels: false, defaultRange: initial),
                    new ChartAxis("Y", Scale.Get(AxisY), scaleKey: AxisY, showTickLabels: false, defaultRange: initial),
                    series,
                    equalAspect: true,
                    appliedSettingsText: appliedText,
                    scaleText: BuildScaleText((AxisX, "X", (AxisRange?)initial), (AxisY, "Y", (AxisRange?)initial))),
            };
        }
    }

    /// <summary>真円精度のモジュール（contracts/analysis-module.md）。</summary>
    public sealed class CircularityModule : IAnalysisModule
    {
        public const string ModuleId = "Circularity";

        public string Id => ModuleId;

        public string DisplayNameKey => "Analysis_Circularity";

        public int Order => 20;

        /// <summary>X と Y。説明行のないデータでは 1 列目と 2 列目（data-model §2）。役割からの選び方は US2 で足す。</summary>
        public ColumnRequirement Columns { get; } = new ColumnRequirement(new[] { "X", "Y" }, ColumnRequirement.MachinePositionPair, "ColumnUsage_MachinePair");

        public AnalysisViewModelBase CreateViewModel(AnalysisContext context) => new CircularityViewModel(context, Columns);

        /// <summary>
        /// 半径と中心を書く（T104。contracts/state-file.md の例）。偏差スケールは目盛（scale の deviationScale）なので、ここには書かない。
        /// </summary>
        public JsonElement SaveSettings(AnalysisViewModelBase vm)
        {
            var c = (CircularityViewModel)vm;
            var input = c.InputSettings;
            var applied = c.AppliedSettings;
            return SettingsJson.Build(w => Write(w, input), applied == null ? null : w => Write(w, applied));
        }

        public void LoadSettings(AnalysisViewModelBase vm, JsonElement settings)
        {
            var c = (CircularityViewModel)vm;
            var input = SettingsJson.Input(settings);
            c.RadiusText = SettingsJson.ToText(SettingsJson.Number(input, "radius"));
            c.CenterXText = SettingsJson.ToText(SettingsJson.Number(input, "centerX"));
            c.CenterYText = SettingsJson.ToText(SettingsJson.Number(input, "centerY"));

            var applied = SettingsJson.Applied(settings);
            double? r = SettingsJson.Number(applied, "radius");
            double? x = SettingsJson.Number(applied, "centerX");
            double? y = SettingsJson.Number(applied, "centerY");
            c.SetAppliedToRestore(r.HasValue && x.HasValue && y.HasValue ? new CircularitySettings(r.Value, x.Value, y.Value) : null);
        }

        private static void Write(Utf8JsonWriter w, CircularitySettings s)
        {
            SettingsJson.WriteNumber(w, "radius", s.Radius);
            SettingsJson.WriteNumber(w, "centerX", s.CenterX);
            SettingsJson.WriteNumber(w, "centerY", s.CenterY);
        }
    }
}
