using System;
using System.Collections.Generic;
using System.Threading;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.Data;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.UnitTests.ViewModels
{
    /// <summary>テストの中だけの試しの解析（T028、T030。contracts/analysis-module.md「確かめること」）。</summary>
    public sealed class FakeSettings : IEquatable<FakeSettings>
    {
        public FakeSettings(double factor) => Factor = factor;

        public double Factor { get; }

        public bool Equals(FakeSettings? other) => other != null && Factor.Equals(other.Factor);

        public override bool Equals(object? obj) => Equals(obj as FakeSettings);

        public override int GetHashCode() => Factor.GetHashCode();
    }

    public sealed class FakeAnalysisViewModel : AnalysisViewModel<FakeSettings, double[]>
    {
        private double _factor = 1;

        public FakeAnalysisViewModel(AnalysisContext context, ColumnRequirement columns)
            : base(context, FakeAnalysisModule.ModuleId, columns)
        {
        }

        /// <summary>計算を止めておくための門（取り消しのテスト）。null なら止めない。</summary>
        public ManualResetEventSlim? Gate { get; set; }

        public int CalculationCount { get; private set; }

        public double Factor
        {
            get => _factor;
            set
            {
                if (SetProperty(ref _factor, value))
                {
                    OnInputChanged();
                }
            }
        }

        protected override FakeSettings CaptureInputSettings() => new FakeSettings(Factor);

        protected override IReadOnlyList<SettingsError> Validate(FakeSettings settings, AnalysisInput input) =>
            settings.Factor > 0 ? Array.Empty<SettingsError>() : new[] { new SettingsError(nameof(Factor), SettingsErrorCode.MustBePositive) };

        protected override double[] Calculate(FakeSettings settings, AnalysisInput input, CancellationToken cancellationToken)
        {
            CalculationCount++;
            if (Gate != null)
            {
                while (!Gate.Wait(10))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            var src = input.Series[0];
            var y = new double[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                y[i] = src[i] * settings.Factor;
            }

            return y;
        }

        protected override ParityNotes GetParityNotes(double[] result) => ParityNotes.None;

        protected override IReadOnlyList<ChartModel> BuildCharts(FakeSettings applied, double[] result)
        {
            var x = new double[result.Length];
            for (int i = 0; i < x.Length; i++)
            {
                x[i] = i + 1;
            }

            return new[]
            {
                new ChartModel("Main", BuildTitle("AppTitle"), new ChartAxis("x", Scale.Get("x")), new ChartAxis("y", Scale.Get("y")),
                    new[] { new ChartSeries("s", x, result, SeriesStyle.Line, 0) },
                    appliedSettingsText: "factor=" + applied.Factor),
            };
        }
    }

    public sealed class FakeAnalysisModule : IAnalysisModule
    {
        public const string ModuleId = "FakeForTests";

        public string Id => ModuleId;

        public string DisplayNameKey => "AppTitle";

        public int Order => 999;

        public ColumnRequirement Columns { get; } = new ColumnRequirement(new[] { "A" });

        public AnalysisViewModelBase CreateViewModel(AnalysisContext context) => new FakeAnalysisViewModel(context, Columns);

        public System.Text.Json.JsonElement SaveSettings(AnalysisViewModelBase vm)
        {
            var f = (FakeAnalysisViewModel)vm;
            return SettingsJson.Build(
                w => SettingsJson.WriteNumber(w, "factor", f.Factor),
                f.AppliedSettings == null ? null : w => SettingsJson.WriteNumber(w, "factor", f.AppliedSettings.Factor));
        }

        public void LoadSettings(AnalysisViewModelBase vm, System.Text.Json.JsonElement settings)
        {
            var f = (FakeAnalysisViewModel)vm;
            f.Factor = SettingsJson.Number(SettingsJson.Input(settings), "factor") ?? 1;
            var applied = SettingsJson.Number(SettingsJson.Applied(settings), "factor");
            f.SetAppliedToRestore(applied.HasValue ? new FakeSettings(applied.Value) : null);
        }
    }

    internal static class FakeData
    {
        public static Dataset Dataset(string name = "fake.csv", int points = 5)
        {
            var a = new double[points];
            var b = new double[points];
            for (int i = 0; i < points; i++)
            {
                a[i] = i + 1;
                b[i] = (i + 1) * 10;
            }

            return new Dataset(Guid.NewGuid(), name, SourceFormat.TwoColumn, Array.Empty<string>(), new[]
            {
                Column.FromDecimals(0, null, ColumnRole.Unknown(), a),
                Column.FromDecimals(1, null, ColumnRole.Unknown(), b),
            });
        }
    }
}
