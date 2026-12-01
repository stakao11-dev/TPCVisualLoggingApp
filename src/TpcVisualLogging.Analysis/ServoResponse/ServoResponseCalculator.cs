using System;
using System.Collections.Generic;
using System.Threading;
using TpcVisualLogging.Analysis.Common;

namespace TpcVisualLogging.Analysis.ServoResponse
{
    /// <summary>サーボ応答精度の設定（data-model §2）。</summary>
    public sealed record ServoResponseSettings(double ControlCycleMs);

    /// <summary>サーボ応答精度の結果。2 点目からの各点の時間と、2 つの列の速度。</summary>
    public sealed class ServoResponseResult
    {
        public ServoResponseResult(double[] timeMs, double[] speed1, double[] speed2, double quantizationErrorPps, ParityNotes notes)
        {
            TimeMs = timeMs;
            Speed1 = speed1;
            Speed2 = speed2;
            QuantizationErrorPps = quantizationErrorPps;
            Notes = notes;
        }

        /// <summary>時間 [ms]。2 点目を 0 とする。</summary>
        public double[] TimeMs { get; }

        /// <summary>第 1 列の速度 [pps]。</summary>
        public double[] Speed1 { get; }

        /// <summary>第 2 列の速度 [pps]。</summary>
        public double[] Speed2 { get; }

        /// <summary>量子化誤差 [pps]（1000 ÷ 制御周期。FR-020）。</summary>
        public double QuantizationErrorPps { get; }

        public ParityNotes Notes { get; }
    }

    /// <summary>
    /// サーボ応答精度の計算（T052。FR-017〜FR-021、research R1）。TPC-Excel V11 の Module2.speedcalc と同じ式。
    /// </summary>
    public sealed class ServoResponseCalculator : IAnalysisCalculator<ServoResponseSettings, ServoResponseResult>
    {
        public IReadOnlyList<SettingsError> Validate(ServoResponseSettings settings, AnalysisInput input)
        {
            var errors = new List<SettingsError>();
            double c = settings.ControlCycleMs;
            if (double.IsNaN(c) || double.IsInfinity(c))
            {
                errors.Add(new SettingsError(nameof(ServoResponseSettings.ControlCycleMs), SettingsErrorCode.NotFinite));
            }
            else if (!(c > 0))
            {
                errors.Add(new SettingsError(nameof(ServoResponseSettings.ControlCycleMs), SettingsErrorCode.MustBePositive));
            }

            if (input.PointCount < 2)
            {
                errors.Add(new SettingsError("Data", SettingsErrorCode.NotEnoughPoints));
            }

            return errors;
        }

        public ServoResponseResult Calculate(ServoResponseSettings settings, AnalysisInput input, CancellationToken cancellationToken)
        {
            if (input.Series.Count < 2)
            {
                throw new ArgumentException("2 つの列が要る。", nameof(input));
            }

            double cycle = settings.ControlCycleMs;
            var p1 = input.Series[0];
            var p2 = input.Series[1];
            int n = Math.Max(0, input.PointCount - 1);
            var time = new double[n];
            var s1 = new double[n];
            var s2 = new double[n];
            for (int i = 0; i < n; i++)
            {
                if ((i & 0xFFFF) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                // VBA: feed = pos - prepos、pps = feed * 1000 / rtctim。時間は 2 点目を 0 として制御周期ずつ増やす
                // （VBA は足していくが、整数の ms では掛け算と同じ値になる。小数でも誤差がたまらないよう掛け算にする）
                time[i] = i * cycle;
                s1[i] = (p1[i + 1] - p1[i]) * 1000 / cycle;
                s2[i] = (p2[i + 1] - p2[i]) * 1000 / cycle;
            }

            var notes = new List<ParityNote>();
            TpcExcelLimits.AddPointLimitNote(input.PointCount, notes);
            if (cycle != Math.Floor(cycle))
            {
                notes.Add(new ParityNote(ParityNoteKind.NonIntegerControlCycle));
            }

            return new ServoResponseResult(time, s1, s2, 1000 / cycle, new ParityNotes(notes));
        }
    }
}
