using System;

namespace TpcVisualLogging.Analysis.Common
{
    /// <summary>
    /// TPC-Excel の VBA と同じ結果を出すための計算（research R1。constitution 原則 II）。
    /// </summary>
    public static class VbaMath
    {
        /// <summary>
        /// VBA の Mod。割られる数と割る数を偶数丸め（0.5 ちょうどは偶数へ）で整数にしてから剰余を求める。
        /// 符号は割られる数に合わせる（C# の % と同じ）。
        /// 0.5 ちょうどの丸めは、V11 の正解値（開始 30° の範囲の点の数）で確かめる（research R1「確かめること」）。
        /// </summary>
        public static double Mod(double dividend, double divisor)
        {
            long a = (long)Math.Round(dividend, MidpointRounding.ToEven);
            long b = (long)Math.Round(divisor, MidpointRounding.ToEven);
            if (b == 0)
            {
                throw new DivideByZeroException();
            }

            return a % b;
        }
    }
}
