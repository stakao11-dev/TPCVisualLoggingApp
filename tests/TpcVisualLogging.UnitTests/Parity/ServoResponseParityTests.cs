using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Analysis.ServoResponse;
using TpcVisualLogging.UnitTests.Support;

namespace TpcVisualLogging.UnitTests.Parity
{
    /// <summary>
    /// サーボ応答精度を V11 の正解値と比べる（T042。SC-001）。
    /// 「測定結果」シートの G（時間）、H（第 1 列の速度）、J（時間）、K（第 2 列の速度）。4 行目から。
    /// </summary>
    [TestFixture]
    public class ServoResponseParityTests : ParityTestBase
    {
        public static IEnumerable<V11Inputs.Servo> Cases() => V11Inputs.ServoCases();

        [TestCaseSource(nameof(Cases))]
        public void MatchesV11(V11Inputs.Servo c)
        {
            var input = LoadSample(c.Sample);
            var result = new ServoResponseCalculator().Calculate(new ServoResponseSettings(c.ControlCycleMs), input, CancellationToken.None);
            var expected = ExpectedValues.Load(c.ExpectedFile);

            var g = expected.Column("G", 4);
            var h = expected.Column("H", 4);
            var j = expected.Column("J", 4);
            var k = expected.Column("K", 4);

            Assert.That(result.TimeMs.Length, Is.EqualTo(c.Points - 1));
            Assert.That(g.Count, Is.EqualTo(result.TimeMs.Length));
            Assert.That(k.Count, Is.EqualTo(result.TimeMs.Length));
            for (int i = 0; i < result.TimeMs.Length; i++)
            {
                Tolerance.AssertClose("Servo.Time", g[i], result.TimeMs[i], $"{c.Sample} G{i + 4}");
                Tolerance.AssertClose("Servo.Time", j[i], result.TimeMs[i], $"{c.Sample} J{i + 4}");
                Tolerance.AssertClose("Servo.Speed", h[i], result.Speed1[i], $"{c.Sample} H{i + 4}");
                Tolerance.AssertClose("Servo.Speed", k[i], result.Speed2[i], $"{c.Sample} K{i + 4}");
            }

            Assert.That(result.QuantizationErrorPps, Is.EqualTo(250));
        }
    }
}
