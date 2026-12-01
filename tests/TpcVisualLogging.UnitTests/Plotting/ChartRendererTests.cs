using System.Linq;
using NUnit.Framework;
using ScottPlot;
using TpcVisualLogging.Plotting;
using TpcVisualLogging.ViewModels.Charts;
using TpcVisualLogging.ViewModels.Scales;

namespace TpcVisualLogging.UnitTests.Plotting
{
    /// <summary>
    /// グラフを描く部品（ChartRenderer）。MVP を画面で確かめて気づいた点（docs/02_design/discussions/2026-12-01_spec001-mvp-review.md）の
    /// #1（日本語の文字が □）、#2（注記が重なる）、#6（真円精度の全体が見えない）を確かめる。
    /// </summary>
    [TestFixture]
    public class ChartRendererTests
    {
        private const double R = 50000;

        private static ChartModel CircleLike(string appliedText = "半径 50000  中心 (750000, 800000)  スケール 50", string[]? notes = null)
        {
            var range = new AxisRange(-(R * 7 / 6), R * 7 / 6);
            return new ChartModel(
                "Main",
                "真円精度\n2026/12/01 9:30:00\ncirsmpl2.csv",
                new ChartAxis("X", range, showTickLabels: false),
                new ChartAxis("Y", range, showTickLabels: false),
                new[] { new ChartSeries("理想円", new[] { -R, 0, R }, new[] { 0, R, 0.0 }, SeriesStyle.Line, 0) },
                equalAspect: true,
                appliedSettingsText: appliedText,
                notes: notes ?? new[] { "※量子化誤差 250 pps" });
        }

        [Test]
        public void ApplyingTwice_DoesNotDuplicatePlottablesOrAxisRules()
        {
            var plot = new Plot();

            ChartRenderer.Apply(plot, CircleLike());
            int plottables = plot.GetPlottables().Count();
            int rules = plot.Axes.Rules.Count;
            ChartRenderer.Apply(plot, CircleLike());
            ChartRenderer.Apply(plot, CircleLike());

            Assert.That(plot.GetPlottables().Count(), Is.EqualTo(plottables), "描き直しても注記や系列が重ならない（#2）");
            Assert.That(plot.Axes.Rules.Count, Is.EqualTo(rules), "描き直しても縦横の決まりが重ならない");
        }

        [TestCase(900, 400)]
        [TestCase(400, 900)]
        [TestCase(700, 700)]
        public void EqualAspect_ShowsWholeRequestedRange(int width, int height)
        {
            var plot = ChartRenderer.Render(CircleLike());

            plot.GetImageBytes(width, height, ImageFormat.Png);
            var limits = plot.Axes.GetLimits();

            double want = R * 7 / 6;
            Assert.That(limits.Left, Is.LessThanOrEqualTo(-want + 1e-6), "左");
            Assert.That(limits.Right, Is.GreaterThanOrEqualTo(want - 1e-6), "右");
            Assert.That(limits.Bottom, Is.LessThanOrEqualTo(-want + 1e-6), "下（横長でも上下が切れない。#6）");
            Assert.That(limits.Top, Is.GreaterThanOrEqualTo(want - 1e-6), "上");
        }

        [Test]
        public void JapaneseAnnotation_UsesFontThatCanDrawIt()
        {
            var plot = ChartRenderer.Render(CircleLike());

            var annotations = plot.GetPlottables().OfType<ScottPlot.Plottables.Annotation>().ToList();
            Assert.That(annotations, Is.Not.Empty);
            foreach (var a in annotations)
            {
                Assert.That(a.LabelFontName, Is.EqualTo(Fonts.Detect(a.Text)), "日本語の文字を描けるフォントを選ぶ（#1）");
            }
        }

        [Test]
        public void NotesCanBeLeftOutForScreen()
        {
            // 画面では、注記はグラフの下（WPF）に出す（research R19）。グラフの中には描かない
            var plot = new Plot();
            ChartRenderer.Apply(plot, CircleLike(), includeNotes: false);

            Assert.That(plot.GetPlottables().OfType<ScottPlot.Plottables.Annotation>().Select(a => a.Text), Has.None.Contains("量子化誤差"));
        }
    }
}
