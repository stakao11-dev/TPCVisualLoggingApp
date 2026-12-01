using System;
using System.Collections.Generic;
using System.Threading;
using TpcVisualLogging.Analysis.Common;

namespace TpcVisualLogging.Analysis.Linearity
{
    /// <summary>直線精度の設定（data-model §2）。範囲は点の番号（1 始まり）。</summary>
    public sealed record LinearitySettings(double StartX, double StartY, double EndX, double EndY, int RangeStart, int RangeEnd);

    /// <summary>直線精度の結果。全点の Ex、Ey、L と、解析する範囲。</summary>
    public sealed class LinearityResult
    {
        public LinearityResult(double[] ex, double[] ey, double[] l, int rangeStart, int rangeEnd, ParityNotes notes)
        {
            Ex = ex;
            Ey = ey;
            L = l;
            RangeStart = rangeStart;
            RangeEnd = rangeEnd;
            Notes = notes;
        }

        /// <summary>全点の誤差の X 成分（V11 の C 列）。</summary>
        public double[] Ex { get; }

        /// <summary>全点の誤差の Y 成分（V11 の D 列）。</summary>
        public double[] Ey { get; }

        /// <summary>全点の誤差の長さ（V11 の E 列。常に正）。</summary>
        public double[] L { get; }

        /// <summary>解析する範囲の開始の点の番号（1 始まり）。</summary>
        public int RangeStart { get; }

        /// <summary>解析する範囲の終了の点の番号（1 始まり）。</summary>
        public int RangeEnd { get; }

        public ParityNotes Notes { get; }
    }

    /// <summary>
    /// 直線精度の計算（T054。FR-028〜FR-031、research R1）。TPC-Excel V11 の Module11.linearity_chk と同じ式・同じ演算の順。
    /// VBA は 1 点目から終了の点まで求めるが、結果の CSV（FR-042）のために全点で求める（範囲の点の値は同じ）。
    /// </summary>
    public sealed class LinearityCalculator : IAnalysisCalculator<LinearitySettings, LinearityResult>
    {
        public IReadOnlyList<SettingsError> Validate(LinearitySettings settings, AnalysisInput input)
        {
            var errors = new List<SettingsError>();
            foreach (var (name, value) in new[]
            {
                (nameof(LinearitySettings.StartX), settings.StartX),
                (nameof(LinearitySettings.StartY), settings.StartY),
                (nameof(LinearitySettings.EndX), settings.EndX),
                (nameof(LinearitySettings.EndY), settings.EndY),
            })
            {
                if (double.IsNaN(value) || double.IsInfinity(value))
                {
                    errors.Add(new SettingsError(name, SettingsErrorCode.NotFinite));
                }
            }

            if (errors.Count == 0 && settings.StartX == settings.EndX && settings.StartY == settings.EndY)
            {
                errors.Add(new SettingsError("Line", SettingsErrorCode.LineStartEqualsEnd));
            }

            if (settings.RangeStart < 1 || settings.RangeEnd > input.PointCount || settings.RangeStart > settings.RangeEnd)
            {
                errors.Add(new SettingsError("Range", SettingsErrorCode.RangeOutOfData));
            }

            return errors;
        }

        public LinearityResult Calculate(LinearitySettings settings, AnalysisInput input, CancellationToken cancellationToken)
        {
            var xs = input.Series[0];
            var ys = input.Series[1];
            int n = input.PointCount;
            var ex = new double[n];
            var ey = new double[n];
            var l = new double[n];

            double rx0 = settings.StartX;
            double ry0 = settings.StartY;
            double rx1 = settings.EndX;
            double ry1 = settings.EndY;

            for (int i = 0; i < n; i++)
            {
                if ((i & 0xFFFF) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                double x0 = xs[i];
                double y0 = ys[i];

                // VBA と同じ形:
                // ex0 = ((ry1 - ry0) ^ 2 * (x0 - rx0) - (rx1 - rx0) * (ry1 - ry0) * (y0 - ry0)) / ((rx1 - rx0) ^ 2 + (ry1 - ry0) ^ 2)
                // ey0 = ((rx1 - rx0) ^ 2 * (y0 - ry0) - (rx1 - rx0) * (ry1 - ry0) * (x0 - rx0)) / ((rx1 - rx0) ^ 2 + (ry1 - ry0) ^ 2)
                // l0 = (ex0 ^ 2 + ey0 ^ 2) ^ 0.5
                double dx = rx1 - rx0;
                double dy = ry1 - ry0;
                double denom = (dx * dx) + (dy * dy);
                ex[i] = ((dy * dy * (x0 - rx0)) - (dx * dy * (y0 - ry0))) / denom;
                ey[i] = ((dx * dx * (y0 - ry0)) - (dx * dy * (x0 - rx0))) / denom;
                l[i] = Math.Pow((ex[i] * ex[i]) + (ey[i] * ey[i]), 0.5);
            }

            var notes = new List<ParityNote>();
            TpcExcelLimits.AddPointLimitNote(n, notes);
            return new LinearityResult(ex, ey, l, settings.RangeStart, settings.RangeEnd, new ParityNotes(notes));
        }
    }
}
