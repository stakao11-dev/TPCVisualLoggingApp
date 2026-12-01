using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Analysis.Linearity;
using TpcVisualLogging.UnitTests.Support;

namespace TpcVisualLogging.UnitTests.Parity
{
    /// <summary>
    /// 直線精度を V11 の正解値と比べる（T044。SC-001）。
    /// C、D、E（全点の Ex、Ey、L）、G〜L（範囲の点の番号、X、Y、Ex、Ey、L）。3 行目から。
    /// </summary>
    [TestFixture]
    public class LinearityParityTests : ParityTestBase
    {
        public static IEnumerable<V11Inputs.Line> Cases() => V11Inputs.LineCases();

        [TestCaseSource(nameof(Cases))]
        public void MatchesV11(V11Inputs.Line c)
        {
            var input = LoadSample(c.Sample);
            var settings = new LinearitySettings(c.StartX, c.StartY, c.EndX, c.EndY, c.RangeStart, c.RangeEnd);
            var result = new LinearityCalculator().Calculate(settings, input, CancellationToken.None);
            var expected = ExpectedValues.Load(c.ExpectedFile);

            var ex = expected.Column("C", 3);
            var ey = expected.Column("D", 3);
            var l = expected.Column("E", 3);
            Assert.That(ex.Count, Is.EqualTo(c.RangeEnd), "VBA は 1 点目から終了の点まで求める");
            for (int i = 0; i < ex.Count; i++)
            {
                Tolerance.AssertClose("Line.Error", ex[i], result.Ex[i], $"{c.Sample} C{i + 3}");
                Tolerance.AssertClose("Line.Error", ey[i], result.Ey[i], $"{c.Sample} D{i + 3}");
                Tolerance.AssertClose("Line.Error", l[i], result.L[i], $"{c.Sample} E{i + 3}");
            }

            var number = expected.Column("G", 3);
            Assert.That(number.Count, Is.EqualTo(c.RangeEnd - c.RangeStart + 1));
            for (int k = 0; k < number.Count; k++)
            {
                int point = (int)number[k];
                Assert.That(point, Is.EqualTo(c.RangeStart + k));
                int i = point - 1;
                Tolerance.AssertClose("Line.Range", expected.Cell(k + 3, "H")!.Value, input.Series[0][i], $"{c.Sample} H{k + 3}");
                Tolerance.AssertClose("Line.Range", expected.Cell(k + 3, "I")!.Value, input.Series[1][i], $"{c.Sample} I{k + 3}");
                Tolerance.AssertClose("Line.Error", expected.Cell(k + 3, "J")!.Value, result.Ex[i], $"{c.Sample} J{k + 3}");
                Tolerance.AssertClose("Line.Error", expected.Cell(k + 3, "K")!.Value, result.Ey[i], $"{c.Sample} K{k + 3}");
                Tolerance.AssertClose("Line.Error", expected.Cell(k + 3, "L")!.Value, result.L[i], $"{c.Sample} L{k + 3}");
            }
        }
    }
}
