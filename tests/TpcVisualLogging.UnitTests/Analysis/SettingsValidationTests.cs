using System.Linq;
using NUnit.Framework;
using TpcVisualLogging.Analysis.Circularity;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.Analysis.Linearity;
using TpcVisualLogging.Analysis.ServoResponse;

namespace TpcVisualLogging.UnitTests.Analysis
{
    /// <summary>設定の検査（T046。FR-017、FR-021、spec の Edge Cases）。</summary>
    [TestFixture]
    public class SettingsValidationTests
    {
        private static readonly AnalysisInput Input = new AnalysisInput(new[] { 0.0, 1, 2, 3, 4 }, new[] { 0.0, 1, 2, 3, 4 });

        [TestCase(0)]
        [TestCase(-1)]
        public void ControlCycle_MustBePositive(double cycle)
        {
            var errors = new ServoResponseCalculator().Validate(new ServoResponseSettings(cycle), Input);

            Assert.That(errors.Single().Code, Is.EqualTo(SettingsErrorCode.MustBePositive));
            Assert.That(errors.Single().Field, Is.EqualTo(nameof(ServoResponseSettings.ControlCycleMs)));
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void ControlCycle_MustBeFinite(double cycle)
        {
            var errors = new ServoResponseCalculator().Validate(new ServoResponseSettings(cycle), Input);

            Assert.That(errors.Single().Code, Is.EqualTo(SettingsErrorCode.NotFinite));
        }

        [TestCase(0.5)]
        [TestCase(0.25)]
        [TestCase(4)]
        public void ControlCycle_AcceptsDecimals(double cycle)
        {
            Assert.That(new ServoResponseCalculator().Validate(new ServoResponseSettings(cycle), Input), Is.Empty);
        }

        [Test]
        public void NonIntegerControlCycle_IsNoted_IntegerIsNot()
        {
            var calc = new ServoResponseCalculator();

            Assert.That(calc.Calculate(new ServoResponseSettings(0.5), Input, default).Notes.Has(ParityNoteKind.NonIntegerControlCycle), Is.True);
            Assert.That(calc.Calculate(new ServoResponseSettings(4), Input, default).Notes.Has(ParityNoteKind.NonIntegerControlCycle), Is.False);
        }

        [Test]
        public void Servo_NeedsTwoPoints()
        {
            var one = new AnalysisInput(new[] { 1.0 }, new[] { 2.0 });

            Assert.That(new ServoResponseCalculator().Validate(new ServoResponseSettings(4), one).Single().Code, Is.EqualTo(SettingsErrorCode.NotEnoughPoints));
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void Radius_MustBePositive(double radius)
        {
            var errors = new CircularityCalculator().Validate(new CircularitySettings(radius, 0, 0), Input);

            Assert.That(errors.Single().Field, Is.EqualTo(nameof(CircularitySettings.Radius)));
            Assert.That(errors.Single().Code, Is.EqualTo(SettingsErrorCode.MustBePositive));
        }

        [Test]
        public void Center_MustBeFinite()
        {
            var errors = new CircularityCalculator().Validate(new CircularitySettings(1, double.NaN, 0), Input);

            Assert.That(errors.Single().Field, Is.EqualTo(nameof(CircularitySettings.CenterX)));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void DeviationScale_MustBePositive(double scale)
        {
            Assert.That(CircularityCalculator.ValidateScale(scale).Single().Code, Is.EqualTo(SettingsErrorCode.MustBePositive));
            Assert.That(CircularityCalculator.ValidateScale(10), Is.Empty);
        }

        [Test]
        public void LineStartEqualsEnd_IsError()
        {
            var errors = new LinearityCalculator().Validate(new LinearitySettings(1, 2, 1, 2, 1, 5), Input);

            Assert.That(errors.Single().Code, Is.EqualTo(SettingsErrorCode.LineStartEqualsEnd));
        }

        [TestCase(0, 5)]
        [TestCase(1, 6)]
        [TestCase(4, 3)]
        public void LineRange_OutOfData_IsError(int start, int end)
        {
            var errors = new LinearityCalculator().Validate(new LinearitySettings(0, 0, 1, 1, start, end), Input);

            Assert.That(errors.Single().Code, Is.EqualTo(SettingsErrorCode.RangeOutOfData));
        }

        [Test]
        public void LineRange_WholeData_IsValid()
        {
            Assert.That(new LinearityCalculator().Validate(new LinearitySettings(0, 0, 1, 1, 1, 5), Input), Is.Empty);
        }
    }
}
