using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace TpcVisualLogging.UnitTests.Support
{
    /// <summary>答えが式で分かる作ったデータ（SC-003、SC-005）。</summary>
    public static class SyntheticData
    {
        /// <summary>きれいな円。点はすべて半径ちょうどの上（ずれは 0）。<paramref name="startAngleDeg"/> から反時計回り。</summary>
        public static (double[] X, double[] Y) Circle(double radius, double centerX, double centerY, int points, double startAngleDeg = 0)
        {
            var x = new double[points];
            var y = new double[points];
            for (int i = 0; i < points; i++)
            {
                double a = (startAngleDeg + (360.0 * i / points)) * Math.PI / 180.0;
                x[i] = centerX + (radius * Math.Cos(a));
                y[i] = centerY + (radius * Math.Sin(a));
            }

            return (x, y);
        }

        /// <summary>真右・真上・真左・真下の 4 点（中心からちょうど軸の上。計算の癖 B）を含む円。整数の座標。</summary>
        public static (double[] X, double[] Y) CircleWithOnAxisPoints(double radius, double centerX, double centerY)
        {
            // 0°、45°、90°、135°、180°、225°、270°、315°。軸の上の点は座標がちょうど整数になる。
            double r45 = Math.Round(radius / Math.Sqrt(2));
            double[] dx = { radius, r45, 0, -r45, -radius, -r45, 0, r45 };
            double[] dy = { 0, r45, radius, r45, 0, -r45, -radius, -r45 };
            var x = new double[dx.Length];
            var y = new double[dy.Length];
            for (int i = 0; i < dx.Length; i++)
            {
                x[i] = centerX + dx[i];
                y[i] = centerY + dy[i];
            }

            return (x, y);
        }

        /// <summary>まっすぐな直線（点はすべて直線の上。整数の座標になる向き）。</summary>
        public static (double[] X, double[] Y) Line(double startX, double startY, double stepX, double stepY, int points)
        {
            var x = new double[points];
            var y = new double[points];
            for (int i = 0; i < points; i++)
            {
                x[i] = startX + (stepX * i);
                y[i] = startY + (stepY * i);
            }

            return (x, y);
        }

        /// <summary>一定の速度の動き（1 点ごとに <paramref name="step"/> pls 進む）。2 列とも同じ。</summary>
        public static (double[] A, double[] B) ConstantSpeed(double start, double step, int points)
        {
            var a = new double[points];
            var b = new double[points];
            for (int i = 0; i < points; i++)
            {
                a[i] = start + (step * i);
                b[i] = start + (step * i);
            }

            return (a, b);
        }

        /// <summary>2 列の CSV（説明行なし）を書く。<paramref name="path"/> に書き、パスを返す。</summary>
        public static string WriteTwoColumnCsv(string path, double[] a, double[] b, Encoding? encoding = null)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < a.Length; i++)
            {
                sb.Append(a[i].ToString("R", CultureInfo.InvariantCulture)).Append(',')
                  .Append(b[i].ToString("R", CultureInfo.InvariantCulture)).Append("\r\n");
            }

            File.WriteAllText(path, sb.ToString(), encoding ?? new UTF8Encoding(false));
            return path;
        }

        /// <summary>テストごとの作業フォルダ（TestResults の下）。</summary>
        public static string WorkDir(string name)
        {
            string dir = Path.Combine(RepoPaths.UnitTestsProject, "TestResults", "work", name);
            Directory.CreateDirectory(dir);
            return dir;
        }
    }
}
