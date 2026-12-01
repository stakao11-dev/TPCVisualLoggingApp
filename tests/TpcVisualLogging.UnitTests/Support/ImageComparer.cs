using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace TpcVisualLogging.UnitTests.Support
{
    /// <summary>
    /// 正解の画像との比較（ADR-013、research R16）。画素で比べ、許容差を持たせる。
    /// 食い違ったら、実際の画像と差分の画像を TestResults/images/ に書く。
    /// 正解の画像（Baselines/）を置き換えるのは、人が差分を見て正しいと判断したときだけ。AI エージェントは置き換えない。
    /// </summary>
    public static class ImageComparer
    {
        /// <summary>1 画素の色の違い（0〜255）がこれ以下なら同じとみなす。</summary>
        public const int ChannelTolerance = 16;

        /// <summary>違う画素がこの割合以下なら同じとみなす。</summary>
        public const double AllowedDifferentFraction = 0.002;

        public static string BaselineDir => Path.Combine(RepoPaths.UnitTestsProject, "Baselines");

        public static string ResultDir => Path.Combine(RepoPaths.UnitTestsProject, "TestResults", "images");

        /// <summary>
        /// 比べる。正解の画像がなければ、実際の画像を TestResults に書いて「正解がない」を返す（人が見て Baselines に置く）。
        /// </summary>
        public static ComparisonResult Compare(string name, byte[] actualPng)
        {
            Directory.CreateDirectory(ResultDir);
            string actualPath = Path.Combine(ResultDir, name + ".actual.png");
            File.WriteAllBytes(actualPath, actualPng);

            string baselinePath = Path.Combine(BaselineDir, name + ".png");
            if (!File.Exists(baselinePath))
            {
                return ComparisonResult.NoBaseline(actualPath);
            }

            using var expected = new Bitmap(baselinePath);
            using var actualStream = new MemoryStream(actualPng);
            using var actual = new Bitmap(actualStream);
            if (expected.Width != actual.Width || expected.Height != actual.Height)
            {
                return ComparisonResult.Different(1.0, actualPath, null, "大きさが違う");
            }

            int different = 0;
            using var diff = new Bitmap(actual.Width, actual.Height, PixelFormat.Format24bppRgb);
            for (int y = 0; y < actual.Height; y++)
            {
                for (int x = 0; x < actual.Width; x++)
                {
                    var e = expected.GetPixel(x, y);
                    var a = actual.GetPixel(x, y);
                    bool same = Math.Abs(e.R - a.R) <= ChannelTolerance && Math.Abs(e.G - a.G) <= ChannelTolerance && Math.Abs(e.B - a.B) <= ChannelTolerance;
                    if (!same)
                    {
                        different++;
                    }

                    diff.SetPixel(x, y, same ? Color.FromArgb(e.R / 4 + 191, e.G / 4 + 191, e.B / 4 + 191) : Color.Red);
                }
            }

            double fraction = (double)different / (actual.Width * actual.Height);
            if (fraction <= AllowedDifferentFraction)
            {
                return ComparisonResult.Same(fraction);
            }

            string diffPath = Path.Combine(ResultDir, name + ".diff.png");
            diff.Save(diffPath, ImageFormat.Png);
            return ComparisonResult.Different(fraction, actualPath, diffPath, null);
        }

        public sealed class ComparisonResult
        {
            private ComparisonResult(bool isSame, bool hasBaseline, double fraction, string? actualPath, string? diffPath, string? reason)
            {
                IsSame = isSame;
                HasBaseline = hasBaseline;
                DifferentFraction = fraction;
                ActualPath = actualPath;
                DiffPath = diffPath;
                Reason = reason;
            }

            public bool IsSame { get; }

            public bool HasBaseline { get; }

            public double DifferentFraction { get; }

            public string? ActualPath { get; }

            public string? DiffPath { get; }

            public string? Reason { get; }

            public static ComparisonResult Same(double fraction) => new ComparisonResult(true, true, fraction, null, null, null);

            public static ComparisonResult NoBaseline(string actualPath) => new ComparisonResult(false, false, 0, actualPath, null, "正解の画像がない");

            public static ComparisonResult Different(double fraction, string actualPath, string? diffPath, string? reason) =>
                new ComparisonResult(false, true, fraction, actualPath, diffPath, reason);

            public override string ToString() =>
                IsSame ? "同じ" : $"{Reason ?? "違う"}（違う画素の割合 {DifferentFraction:P2}）実際: {ActualPath} 差分: {DiffPath}";
        }
    }
}
