using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TpcVisualLogging.Analysis.Circularity;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.ViewModels.Analyses.Circularity
{
    /// <summary>
    /// 真円精度の ViewModel（T057。FR-022〜FR-027）。
    /// 半径と中心は解析の設定（「解析」で計算し直す）、偏差スケールは目盛（変えたらすぐ、ずれの拡大だけを描き直す）。
    /// </summary>
    public sealed class CircularityViewModel : AnalysisViewModel<CircularitySettings, CircularityResult>
    {
        public const string AxisX = "X";
        public const string AxisY = "Y";

        /// <summary>偏差スケールの初めの値（TPC-Excel の説明書の例。目盛なので利用者がすぐ変えられる）。</summary>
        public const double DefaultDeviationScale = 50;

        private static readonly CircularityCalculator Calculator = new CircularityCalculator();

        private string _radiusText = string.Empty;
        private string _centerXText = string.Empty;
        private string _centerYText = string.Empty;
        private string _deviationScaleText;
        private IReadOnlyList<string> _scaleMessages = Array.Empty<string>();

        public CircularityViewModel(AnalysisContext context, ColumnRequirement columns)
            : base(context, CircularityModule.ModuleId, columns)
        {
            Scale.DeviationScale = DefaultDeviationScale;
            _deviationScaleText = Text.FormatNumber(DefaultDeviationScale);
        }

        public string RadiusText
        {
            get => _radiusText;
            set
            {
                if (SetProperty(ref _radiusText, value ?? string.Empty))
                {
                    OnInputChanged();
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

        /// <summary>偏差スケールの入力欄（目盛。0 より大きい値だけを使う）。</summary>
        public string DeviationScaleText
        {
            get => _deviationScaleText;
            set
            {
                if (!SetProperty(ref _deviationScaleText, value ?? string.Empty))
                {
                    return;
                }

                double scale = Text.ParseNumber(_deviationScaleText);
                var errors = CircularityCalculator.ValidateScale(scale);
                ScaleMessages = errors.Select(Text.ErrorMessage).ToList();
                if (errors.Count == 0)
                {
                    Scale.DeviationScale = scale;
                }
            }
        }

        /// <summary>帯の「目盛」で数値を入れる軸（FR-036）。</summary>
        public override IReadOnlyList<(string Key, string Label)> ScaleAxisDefinitions { get; } = new[] { (AxisX, "X"), (AxisY, "Y") };

        /// <summary>
        /// 偏差スケールがマウス（Ctrl + ホイール）や保存した目盛の呼び出しで変わったら、入力欄を合わせる（FR-035、User Story 4 の受け入れ条件 3）。
        /// </summary>
        protected override void OnScaleStateChanged()
        {
            if (Scale.DeviationScale is double d && !d.Equals(Text.ParseNumber(_deviationScaleText)))
            {
                SetProperty(ref _deviationScaleText, Text.FormatNumber(d), nameof(DeviationScaleText));
                ScaleMessages = Array.Empty<string>();
            }
        }

        /// <summary>目盛の入力の誤り。</summary>
        public IReadOnlyList<string> ScaleMessages
        {
            get => _scaleMessages;
            private set => SetProperty(ref _scaleMessages, value);
        }

        protected override CircularitySettings CaptureInputSettings() =>
            new CircularitySettings(Text.ParseNumber(RadiusText), Text.ParseNumber(CenterXText), Text.ParseNumber(CenterYText));

        protected override IReadOnlyList<SettingsError> Validate(CircularitySettings settings, AnalysisInput input) => Calculator.Validate(settings, input);

        protected override CircularityResult Calculate(CircularitySettings settings, AnalysisInput input, CancellationToken cancellationToken) =>
            Calculator.Calculate(settings, input, cancellationToken);

        protected override ParityNotes GetParityNotes(CircularityResult result) => result.Notes;

        protected override IReadOnlyList<ChartModel> BuildCharts(CircularitySettings applied, CircularityResult result)
        {
            double r = applied.Radius;
            double scale = Scale.DeviationScale ?? DefaultDeviationScale;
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
            double scale = Scale.DeviationScale ?? DefaultDeviationScale;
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
    }
}
