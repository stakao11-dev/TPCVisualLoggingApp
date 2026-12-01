using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq;
using NUnit.Framework;

namespace TpcVisualLogging.UnitTests.Support
{
    /// <summary>
    /// TPC-Excel の正解値と比べるときの許容する誤差（spec SC-001 の仮の値と research R1）。
    /// 相対誤差 1e-9。0 に近い値（|期待値| &lt; 1）は絶対誤差 1e-9 で比べる。
    /// 比べた中での最大の差を記録し、許容する誤差を決める材料にする（T066、T130）。
    /// </summary>
    public static class Tolerance
    {
        public const double Relative = 1e-9;
        public const double Absolute = 1e-9;

        private static readonly ConcurrentDictionary<string, double> MaxRelative = new ConcurrentDictionary<string, double>();
        private static readonly ConcurrentDictionary<string, double> MaxAbsolute = new ConcurrentDictionary<string, double>();

        public static bool IsClose(double expected, double actual)
        {
            double diff = Math.Abs(expected - actual);
            if (Math.Abs(expected) < 1)
            {
                return diff <= Absolute;
            }

            return diff <= Relative * Math.Abs(expected);
        }

        /// <summary>
        /// 期待値と比べ、最大の差を <paramref name="category"/>（解析の名前など）ごとに記録する。
        /// 違っていればテストを失敗させ、どこが違ったかを出す。
        /// </summary>
        public static void AssertClose(string category, double expected, double actual, string where)
        {
            double diff = Math.Abs(expected - actual);
            if (Math.Abs(expected) < 1)
            {
                MaxAbsolute.AddOrUpdate(category, diff, (_, old) => Math.Max(old, diff));
            }
            else
            {
                double rel = diff / Math.Abs(expected);
                MaxRelative.AddOrUpdate(category, rel, (_, old) => Math.Max(old, rel));
            }

            if (!IsClose(expected, actual))
            {
                Assert.Fail(string.Format(CultureInfo.InvariantCulture,
                    "{0}: 期待値 {1:R}、実際 {2:R}（差 {3:R}）", where, expected, actual, diff));
            }
        }

        /// <summary>記録した最大の差（T066 で research.md に写す）。</summary>
        public static string Report()
        {
            var cats = MaxRelative.Keys.Union(MaxAbsolute.Keys).OrderBy(k => k, StringComparer.Ordinal);
            return string.Join(Environment.NewLine, cats.Select(c => string.Format(CultureInfo.InvariantCulture,
                "{0}: 最大の相対誤差 {1:E3}、最大の絶対誤差（|期待値| < 1）{2:E3}",
                c,
                MaxRelative.TryGetValue(c, out var r) ? r : 0,
                MaxAbsolute.TryGetValue(c, out var a) ? a : 0)));
        }
    }
}
