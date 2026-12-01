using System;
using System.Collections.Generic;
using System.Threading;
using TpcVisualLogging.Analysis.Common;

namespace TpcVisualLogging.Analysis.Circularity
{
    /// <summary>真円精度の設定（data-model §2）。偏差スケールは目盛なので、ここには入れない（FR-027）。</summary>
    public sealed record CircularitySettings(double Radius, double CenterX, double CenterY);

    /// <summary>
    /// 真円精度の結果。各点の中心からの位置、角度、距離と、開始 30° の範囲の点の数。
    /// 拡大した位置は偏差スケールで変わるので、<see cref="CircularityCalculator.ScaledPositions"/> で求める（research R11）。
    /// </summary>
    public sealed class CircularityResult
    {
        public CircularityResult(double radius, double[] shiftedX, double[] shiftedY, double[] theta, double[] distance,
            int startRangeCount, IReadOnlyList<int> onAxisPointNumbers, ParityNotes notes)
        {
            RadiusSetting = radius;
            ShiftedX = shiftedX;
            ShiftedY = shiftedY;
            Theta = theta;
            Distance = distance;
            StartRangeCount = startRangeCount;
            OnAxisPointNumbers = onAxisPointNumbers;
            Notes = notes;
        }

        /// <summary>計算に使った半径。</summary>
        public double RadiusSetting { get; }

        /// <summary>中心を (0, 0) に移した X（V11 の A 列）。</summary>
        public double[] ShiftedX { get; }

        /// <summary>中心を (0, 0) に移した Y（V11 の B 列）。</summary>
        public double[] ShiftedY { get; }

        /// <summary>中心から見た角度 [rad]（正しい角度。癖 B を直したもの）。</summary>
        public double[] Theta { get; }

        /// <summary>中心からの距離。</summary>
        public double[] Distance { get; }

        /// <summary>開始 30° の範囲に入る点の数（先頭からこの数の点。V11 の T、U 列）。</summary>
        public int StartRangeCount { get; }

        /// <summary>TPC-Excel では角度が 0 になる、軸の上の点の番号（1 始まり。癖 B）。</summary>
        public IReadOnlyList<int> OnAxisPointNumbers { get; }

        public ParityNotes Notes { get; }
    }

    /// <summary>
    /// 真円精度の計算（T053。FR-022〜FR-027、research R1）。TPC-Excel V11 の Module21.circleckeck、AnalyzeErr と同じ式。
    /// ただし、軸の上の点の角度は正しく求める（計算の癖 B を直す。ADR-011）。開始 30° の判定の丸めは同じ（癖 C）。
    /// </summary>
    public sealed class CircularityCalculator : IAnalysisCalculator<CircularitySettings, CircularityResult>
    {
        /// <summary>開始 30° の範囲の幅 [度]。</summary>
        public const double StartRangeDegrees = 30;

        /// <summary>理想円の点の数（0〜360 度の 1 度刻み）。</summary>
        public const int IdealCirclePoints = 361;

        public IReadOnlyList<SettingsError> Validate(CircularitySettings settings, AnalysisInput input)
        {
            var errors = new List<SettingsError>();
            if (!IsFinite(settings.Radius))
            {
                errors.Add(new SettingsError(nameof(CircularitySettings.Radius), SettingsErrorCode.NotFinite));
            }
            else if (!(settings.Radius > 0))
            {
                errors.Add(new SettingsError(nameof(CircularitySettings.Radius), SettingsErrorCode.MustBePositive));
            }

            if (!IsFinite(settings.CenterX))
            {
                errors.Add(new SettingsError(nameof(CircularitySettings.CenterX), SettingsErrorCode.NotFinite));
            }

            if (!IsFinite(settings.CenterY))
            {
                errors.Add(new SettingsError(nameof(CircularitySettings.CenterY), SettingsErrorCode.NotFinite));
            }

            return errors;
        }

        /// <summary>偏差スケール（目盛）の検査。0 より大きい有限の値。</summary>
        public static IReadOnlyList<SettingsError> ValidateScale(double scale)
        {
            if (!IsFinite(scale))
            {
                return new[] { new SettingsError("DeviationScale", SettingsErrorCode.NotFinite) };
            }

            return scale > 0 ? Array.Empty<SettingsError>() : new[] { new SettingsError("DeviationScale", SettingsErrorCode.MustBePositive) };
        }

        public CircularityResult Calculate(CircularitySettings settings, AnalysisInput input, CancellationToken cancellationToken)
        {
            var xs = input.Series[0];
            var ys = input.Series[1];
            int n = input.PointCount;
            var sx = new double[n];
            var sy = new double[n];
            var theta = new double[n];
            var dist = new double[n];
            var onAxis = new List<int>();

            for (int i = 0; i < n; i++)
            {
                if ((i & 0xFFFF) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                // VBA: シフトﾛｷﾞﾝｸﾞﾃﾞｰﾀ = csvdat - center
                double x = xs[i] - settings.CenterX;
                double y = ys[i] - settings.CenterY;
                sx[i] = x;
                sy[i] = y;

                // Excel の Atan2(x, y) は引数の順が数学と逆なので、数学の atan2(y, x) にあたる（research R1）
                theta[i] = Math.Atan2(y, x);

                // 癖 B: VBA は x * y = 0 のとき角度を 0 にしていた。正しい角度と違う点を記録する
                double vbaTheta = (x * y) != 0 ? theta[i] : 0;
                if (vbaTheta != theta[i])
                {
                    onAxis.Add(i + 1);
                }

                // VBA: ExRadius = Sqr((datX ^ 2) + (datY ^ 2))
                dist[i] = Math.Sqrt((x * x) + (y * y));
            }

            int startCount = CountStartRange(theta);

            var notes = new List<ParityNote>();
            TpcExcelLimits.AddPointLimitNote(n, notes);
            if (onAxis.Count > 0)
            {
                notes.Add(new ParityNote(ParityNoteKind.OnAxisPointAngle, onAxis));
            }

            return new CircularityResult(settings.Radius, sx, sy, theta, dist, startCount, onAxis, new ParityNotes(notes));
        }

        /// <summary>
        /// 偏差スケールで拡大した位置（V11 の Q、R 列）。描く半径 = R + (R ÷ 12 ÷ スケール) × (r − R)（FR-023）。
        /// 偏差スケールを変えたときは、これだけを求め直す（計算し直さない。FR-027）。
        /// </summary>
        public static (double[] X, double[] Y) ScaledPositions(CircularityResult result, double radius, double scale)
        {
            int n = result.Theta.Length;
            var x = new double[n];
            var y = new double[n];
            double errPitch = radius / 12 / scale;
            for (int i = 0; i < n; i++)
            {
                double exRadius = radius + (errPitch * (result.Distance[i] - radius));
                x[i] = Math.Cos(result.Theta[i]) * exRadius;
                y[i] = Math.Sin(result.Theta[i]) * exRadius;
            }

            return (x, y);
        }

        /// <summary>理想円と、理想円 ± R/12 の円（V11 の E〜L 列。0〜360 度の 1 度刻みで、X = R sin、Y = R cos）。</summary>
        public static (double[] X, double[] Y) IdealCircle(double radius)
        {
            var x = new double[IdealCirclePoints];
            var y = new double[IdealCirclePoints];
            double pi = Math.Acos(-1);
            for (int cnt = 0; cnt < IdealCirclePoints; cnt++)
            {
                double t1 = Math.Sin(2 * pi * cnt / 360);
                double t2 = Math.Cos(2 * pi * cnt / 360);
                x[cnt] = radius * t1;
                y[cnt] = radius * t2;
            }

            return (x, y);
        }

        /// <summary>
        /// 開始 30° の範囲に入る点の数（AnalyzeErr と同じ判定。癖 C は同じにする）。
        /// 角度[度] を VBA の Mod で 360 の剰余にし、負なら 360 を足す。1 点目の角度を基準にし、
        /// 基準 ± 30 の外に出た最初の点まで（その点を含む）を範囲に入れる。0°/360° のまたぎは考えない（VBA と同じ）。
        /// </summary>
        private static int CountStartRange(double[] theta)
        {
            double basis = 0;
            for (int i = 0; i < theta.Length; i++)
            {
                double degree = VbaMath.Mod(theta[i] * 180 / Math.PI, 360);
                if (degree < 0)
                {
                    degree += 360;
                }

                if (i == 0)
                {
                    basis = degree;
                }
                else if (degree > basis + StartRangeDegrees || degree < basis - StartRangeDegrees)
                {
                    return i + 1;
                }
            }

            return theta.Length;
        }

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
    }
}
