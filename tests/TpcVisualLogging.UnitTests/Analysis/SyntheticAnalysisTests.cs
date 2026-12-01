using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using TpcVisualLogging.Analysis.Circularity;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.Analysis.Linearity;
using TpcVisualLogging.Analysis.ServoResponse;
using TpcVisualLogging.UnitTests.Support;

namespace TpcVisualLogging.UnitTests.Analysis
{
    /// <summary>
    /// 答えが式で分かる作ったデータ（T045。SC-003、FR-008、FR-024、FR-044）。
    /// 32,000 点を超えるデータも切り捨てずに解析し、TPC-Excel との違いを結果に添える。
    /// </summary>
    [TestFixture]
    public class SyntheticAnalysisTests
    {
        private const int ManyPoints = 50000;

        [Test]
        public void PerfectCircle_HasZeroDeviation_EvenBeyond32000Points()
        {
            var (x, y) = SyntheticData.Circle(50000, 1000, -2000, ManyPoints);
            var result = new CircularityCalculator().Calculate(new CircularitySettings(50000, 1000, -2000), new AnalysisInput(x, y), CancellationToken.None);

            Assert.That(result.ShiftedX.Length, Is.EqualTo(ManyPoints));
            Assert.That(result.Distance.Max(r => Math.Abs(r - 50000)), Is.LessThan(1e-6));
            var (sx, sy) = CircularityCalculator.ScaledPositions(result, 50000, 10);
            for (int i = 0; i < ManyPoints; i += 997)
            {
                Assert.That(Math.Sqrt((sx[i] * sx[i]) + (sy[i] * sy[i])), Is.EqualTo(50000).Within(1e-6), "ずれが 0 なら理想円の上に描く");
            }

            Assert.That(result.Notes.Has(ParityNoteKind.ExceedsTpcExcelPointLimit), Is.True);
        }

        [Test]
        public void StraightLine_HasZeroError_EvenBeyond32000Points()
        {
            var (x, y) = SyntheticData.Line(0, 0, 3, 4, ManyPoints);
            var settings = new LinearitySettings(0, 0, 3.0 * (ManyPoints - 1), 4.0 * (ManyPoints - 1), 1, ManyPoints);
            var result = new LinearityCalculator().Calculate(settings, new AnalysisInput(x, y), CancellationToken.None);

            Assert.That(result.L.Length, Is.EqualTo(ManyPoints));
            Assert.That(result.L.Max(), Is.LessThan(1e-6));
            Assert.That(result.Ex.Max(Math.Abs), Is.LessThan(1e-6));
            Assert.That(result.Ey.Max(Math.Abs), Is.LessThan(1e-6));
            Assert.That(result.Notes.Has(ParityNoteKind.ExceedsTpcExcelPointLimit), Is.True);
        }

        [Test]
        public void ConstantSpeed_GivesConstantSpeed_EvenBeyond32000Points()
        {
            var (a, b) = SyntheticData.ConstantSpeed(100, 7, ManyPoints);
            var result = new ServoResponseCalculator().Calculate(new ServoResponseSettings(0.5), new AnalysisInput(a, b), CancellationToken.None);

            Assert.That(result.Speed1.Length, Is.EqualTo(ManyPoints - 1));
            Assert.That(result.Speed1.All(s => s == 14000), Is.True, "7 pls / 0.5 ms = 14000 pps");
            Assert.That(result.Speed2.All(s => s == 14000), Is.True);
            Assert.That(result.TimeMs[ManyPoints - 2], Is.EqualTo(0.5 * (ManyPoints - 2)), "時間は掛け算で求めるので誤差がたまらない");
            Assert.That(result.Notes.Has(ParityNoteKind.ExceedsTpcExcelPointLimit), Is.True);
            Assert.That(result.Notes.Has(ParityNoteKind.NonIntegerControlCycle), Is.True);
        }

        [Test]
        public void SmallData_HasNoPointLimitNote()
        {
            var (a, b) = SyntheticData.ConstantSpeed(0, 1, 100);
            var result = new ServoResponseCalculator().Calculate(new ServoResponseSettings(4), new AnalysisInput(a, b), CancellationToken.None);

            Assert.That(result.Notes.Notes, Is.Empty);
        }

        [Test]
        public void OnAxisPoints_AreDrawnAtCorrectAngles_AndReported()
        {
            // 0°、45°、90°、135°、180°、225°、270°、315° の 8 点。真右（0°）以外の軸の上の点は、TPC-Excel では 0° に描かれる（癖 B）
            var (x, y) = SyntheticData.CircleWithOnAxisPoints(50000, 750000, 800000);
            var result = new CircularityCalculator().Calculate(new CircularitySettings(50000, 750000, 800000), new AnalysisInput(x, y), CancellationToken.None);

            double Deg(int i) => (result.Theta[i] * 180 / Math.PI + 360) % 360;
            Assert.That(Deg(0), Is.EqualTo(0).Within(1e-9));
            Assert.That(Deg(2), Is.EqualTo(90).Within(1e-9), "真上");
            Assert.That(Deg(4), Is.EqualTo(180).Within(1e-9), "真左");
            Assert.That(Deg(6), Is.EqualTo(270).Within(1e-9), "真下");

            var (sx, sy) = CircularityCalculator.ScaledPositions(result, 50000, 10);
            Assert.That(sx[2], Is.EqualTo(0).Within(1e-6));
            Assert.That(sy[2], Is.EqualTo(50000).Within(1e-6), "真上の点は真上に描く");

            // 真右の点（1 番）は TPC-Excel でも 0° なので違いにならない。真上・真左・真下（3、5、7 番）が違う
            Assert.That(result.OnAxisPointNumbers, Is.EqualTo(new[] { 3, 5, 7 }));
            Assert.That(result.Notes.Has(ParityNoteKind.OnAxisPointAngle), Is.True);
        }
    }
}
