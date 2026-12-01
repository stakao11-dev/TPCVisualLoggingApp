using NUnit.Framework;
using TpcVisualLogging.Analysis.Common;

namespace TpcVisualLogging.UnitTests.Analysis
{
    /// <summary>
    /// VBA の Mod（T023。research R1）。割られる数と割る数を偶数丸めで整数にしてから剰余を求め、符号は割られる数に合わせる。
    /// 真円精度の開始 30° の範囲の判定（計算の癖 C は TPC-Excel と同じにする）で使う。
    /// </summary>
    [TestFixture]
    public class VbaMathTests
    {
        [TestCase(10.0, 360.0, 10.0)]
        [TestCase(370.0, 360.0, 10.0)]
        [TestCase(720.4, 360.0, 0.0)]
        [TestCase(370.6, 360.0, 11.0)]
        [TestCase(359.4, 360.0, 359.0)]
        public void Mod_RoundsThenTakesRemainder(double a, double b, double expected)
        {
            Assert.That(VbaMath.Mod(a, b), Is.EqualTo(expected));
        }

        [TestCase(358.5, 360.0, 358.0)] // 0.5 ちょうどは偶数へ: 358.5 → 358
        [TestCase(359.5, 360.0, 0.0)]   // 359.5 → 360 → 0
        [TestCase(2.5, 360.0, 2.0)]
        [TestCase(3.5, 360.0, 4.0)]
        public void Mod_HalfRoundsToEven(double a, double b, double expected)
        {
            Assert.That(VbaMath.Mod(a, b), Is.EqualTo(expected));
        }

        [TestCase(-30.0, 360.0, -30.0)]
        [TestCase(-30.5, 360.0, -30.0)] // -30.5 → -30（偶数）
        [TestCase(-31.5, 360.0, -32.0)] // -31.5 → -32（偶数）
        [TestCase(-370.0, 360.0, -10.0)]
        [TestCase(-0.4, 360.0, 0.0)]
        public void Mod_SignFollowsDividend(double a, double b, double expected)
        {
            Assert.That(VbaMath.Mod(a, b), Is.EqualTo(expected));
        }

        [Test]
        public void Mod_DivisorIsRoundedToo()
        {
            Assert.That(VbaMath.Mod(10.0, 3.4), Is.EqualTo(1.0)); // 3.4 → 3
        }
    }
}
