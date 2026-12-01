using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Analysis.Circularity;
using TpcVisualLogging.UnitTests.Support;

namespace TpcVisualLogging.UnitTests.Parity
{
    /// <summary>
    /// 真円精度を V11 の正解値と比べる（T043。SC-001）。
    /// A、B（中心を (0, 0) に移した位置）、Q、R（拡大した位置）、T、U（開始 30° の範囲）。3 行目から。
    /// 開始 30° の範囲の点の数が一致することで、VBA の Mod の丸め（research R1）も確かめる。
    /// </summary>
    [TestFixture]
    public class CircularityParityTests : ParityTestBase
    {
        public static IEnumerable<V11Inputs.Circle> Cases() => V11Inputs.CircleCases();

        [TestCaseSource(nameof(Cases))]
        public void MatchesV11(V11Inputs.Circle c)
        {
            var input = LoadSample(c.Sample);
            var result = new CircularityCalculator().Calculate(new CircularitySettings(c.Radius, c.CenterX, c.CenterY), input, CancellationToken.None);
            var (sx, sy) = CircularityCalculator.ScaledPositions(result, c.Radius, c.Scale);
            var expected = ExpectedValues.Load(c.ExpectedFile);

            var a = expected.Column("A", 3);
            var b = expected.Column("B", 3);
            var q = expected.Column("Q", 3);
            var r = expected.Column("R", 3);
            var t = expected.Column("T", 3);
            var u = expected.Column("U", 3);

            Assert.That(a.Count, Is.EqualTo(c.Points));
            Assert.That(q.Count, Is.EqualTo(c.Points));
            for (int i = 0; i < c.Points; i++)
            {
                Tolerance.AssertClose("Circle.Shifted", a[i], result.ShiftedX[i], $"{c.Sample} A{i + 3}");
                Tolerance.AssertClose("Circle.Shifted", b[i], result.ShiftedY[i], $"{c.Sample} B{i + 3}");
                Tolerance.AssertClose("Circle.Scaled", q[i], sx[i], $"{c.Sample} Q{i + 3}");
                Tolerance.AssertClose("Circle.Scaled", r[i], sy[i], $"{c.Sample} R{i + 3}");
            }

            Assert.That(result.StartRangeCount, Is.EqualTo(t.Count), "開始 30° の範囲の点の数");
            for (int i = 0; i < t.Count; i++)
            {
                Tolerance.AssertClose("Circle.Start30", t[i], sx[i], $"{c.Sample} T{i + 3}");
                Tolerance.AssertClose("Circle.Start30", u[i], sy[i], $"{c.Sample} U{i + 3}");
            }

            Assert.That(result.OnAxisPointNumbers, Is.Empty, "サンプルには癖 B で角度が違う点がない（v11-expected-values.md「補足」）");
        }
    }
}
