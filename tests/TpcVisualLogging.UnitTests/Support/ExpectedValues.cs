using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TpcVisualLogging.UnitTests.Support
{
    /// <summary>
    /// TPC-Excel V11 の「測定結果」シートを書き出した正解値（docs/03_reference/tpcexcel/v11-expected-values.md）。
    /// CSV の n 行目がシートの n 行目、列は A、B、… の順。空のセルは null。
    /// </summary>
    public sealed class ExpectedValues
    {
        private readonly List<string[]> _rows;

        private ExpectedValues(List<string[]> rows)
        {
            _rows = rows;
        }

        public static ExpectedValues Load(string fileName)
        {
            var rows = new List<string[]>();
            foreach (var line in File.ReadAllLines(RepoPaths.Expected(fileName), new UTF8Encoding(false)))
            {
                rows.Add(line.Split(','));
            }

            return new ExpectedValues(rows);
        }

        /// <summary>シートの行の数（見出しを含む）。</summary>
        public int RowCount => _rows.Count;

        /// <summary>シートのセル（行は 1 始まり、列は "A" など）。空なら null。</summary>
        public double? Cell(int row, string column)
        {
            int c = ColumnIndex(column);
            if (row < 1 || row > _rows.Count)
            {
                return null;
            }

            var cells = _rows[row - 1];
            if (c >= cells.Length || string.IsNullOrWhiteSpace(cells[c]))
            {
                return null;
            }

            return double.Parse(cells[c], NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        /// <summary>列の値を、<paramref name="fromRow"/> 行目から、空のセルが出るまで返す。</summary>
        public List<double> Column(string column, int fromRow)
        {
            var list = new List<double>();
            for (int r = fromRow; r <= _rows.Count; r++)
            {
                var v = Cell(r, column);
                if (v == null)
                {
                    break;
                }

                list.Add(v.Value);
            }

            return list;
        }

        private static int ColumnIndex(string column)
        {
            int index = 0;
            foreach (char ch in column.ToUpperInvariant())
            {
                index = (index * 26) + (ch - 'A' + 1);
            }

            return index - 1;
        }
    }

    /// <summary>正解値を出したときの入力値（v11-expected-values.md「入力値の一覧」を写したもの）。</summary>
    public static class V11Inputs
    {
        public sealed class Servo
        {
            public Servo(string sample, int points, double controlCycleMs)
            {
                Sample = sample;
                Points = points;
                ControlCycleMs = controlCycleMs;
            }

            public string Sample { get; }
            public int Points { get; }
            public double ControlCycleMs { get; }
            public string ExpectedFile => Path.GetFileNameWithoutExtension(Sample) + "_servo.csv";
            public override string ToString() => Sample;
        }

        public sealed class Circle
        {
            public Circle(string sample, int points, double radius, double centerX, double centerY, double scale)
            {
                Sample = sample;
                Points = points;
                Radius = radius;
                CenterX = centerX;
                CenterY = centerY;
                Scale = scale;
            }

            public string Sample { get; }
            public int Points { get; }
            public double Radius { get; }
            public double CenterX { get; }
            public double CenterY { get; }
            public double Scale { get; }
            public string ExpectedFile => Path.GetFileNameWithoutExtension(Sample) + "_circle.csv";
            public override string ToString() => Sample;
        }

        public sealed class Line
        {
            public Line(string sample, int points, double startX, double startY, double endX, double endY, int rangeStart, int rangeEnd)
            {
                Sample = sample;
                Points = points;
                StartX = startX;
                StartY = startY;
                EndX = endX;
                EndY = endY;
                RangeStart = rangeStart;
                RangeEnd = rangeEnd;
            }

            public string Sample { get; }
            public int Points { get; }
            public double StartX { get; }
            public double StartY { get; }
            public double EndX { get; }
            public double EndY { get; }
            public int RangeStart { get; }
            public int RangeEnd { get; }
            public string ExpectedFile => Path.GetFileNameWithoutExtension(Sample) + "_line.csv";
            public override string ToString() => Sample;
        }

        public static IEnumerable<Servo> ServoCases()
        {
            yield return new Servo("servosmpl1.csv", 1513, 4);
            yield return new Servo("servosmpl2.csv", 2549, 4);
            yield return new Servo("servosmpl3.csv", 689, 4);
        }

        public static IEnumerable<Circle> CircleCases()
        {
            yield return new Circle("cirsmpl1.csv", 1511, 50000, -210000, 400000, 50);
            yield return new Circle("cirsmpl2.csv", 1415, 50000, 750000, 800000, 50);
        }

        public static IEnumerable<Line> LineCases()
        {
            yield return new Line("linsmpl1.csv", 1743, 0, 0, 300000, 400000, 1, 1743);
            yield return new Line("linsmpl2.csv", 1722, 0, 0, -400000, -350000, 1, 1722);
        }
    }
}
