using System;
using System.Collections.Generic;
using System.Linq;

namespace TpcVisualLogging.ViewModels.Scales
{
    /// <summary>軸の範囲（最小と最大）。</summary>
    public readonly struct AxisRange : IEquatable<AxisRange>
    {
        public AxisRange(double min, double max)
        {
            if (!(min < max))
            {
                throw new ArgumentException("最小は最大より小さくする。");
            }

            Min = min;
            Max = max;
        }

        public double Min { get; }

        public double Max { get; }

        public bool Equals(AxisRange other) => Min.Equals(other.Min) && Max.Equals(other.Max);

        public override bool Equals(object? obj) => obj is AxisRange r && Equals(r);

        public override int GetHashCode() => unchecked((Min.GetHashCode() * 397) ^ Max.GetHashCode());

        public override string ToString() => $"[{Min}, {Max}]";
    }

    /// <summary>直線精度の L・Ex・Ey の横軸の選び方（FR-034b、ADR-018）。</summary>
    public enum IndexAxisMode
    {
        /// <summary>点の番号（TPC-Excel と同じ。初め）。</summary>
        PointNumber,

        /// <summary>範囲の中の番号（範囲の始まりを 1 とする。比べるときに起点を合わせる）。</summary>
        RangeIndex,
    }

    /// <summary>
    /// 目盛（data-model §3 の ScaleState）。変えても計算し直さない値（FR-013）。
    /// 軸の名前ごとに範囲か「自動」（null）を持つ。真円精度は偏差スケールも持つ。
    /// 比べるときは、2 つのデータで 1 つの ScaleState を共有する（FR-033）。
    /// </summary>
    public sealed class ScaleState
    {
        private readonly Dictionary<string, AxisRange?> _ranges = new Dictionary<string, AxisRange?>(StringComparer.Ordinal);
        private double? _deviationScale;
        private IndexAxisMode _indexAxis = IndexAxisMode.PointNumber;

        /// <summary>範囲や偏差スケールが変わった。</summary>
        public event EventHandler? Changed;

        public IReadOnlyDictionary<string, AxisRange?> Ranges => _ranges;

        /// <summary>真円精度の偏差スケール（それ以外の解析では null）。</summary>
        public double? DeviationScale
        {
            get => _deviationScale;
            set
            {
                if (value.HasValue && !(value.Value > 0))
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "偏差スケールは 0 より大きくする。");
                }

                if (_deviationScale != value)
                {
                    _deviationScale = value;
                    OnChanged();
                }
            }
        }

        /// <summary>直線精度の L・Ex・Ey の横軸の選び方（表示の選び方なので目盛に持つ。比べるときは両方に効く。FR-034b）。</summary>
        public IndexAxisMode IndexAxis
        {
            get => _indexAxis;
            set
            {
                if (_indexAxis != value)
                {
                    _indexAxis = value;
                    OnChanged();
                }
            }
        }

        /// <summary>軸の範囲。決めていなければ null（自動）。</summary>
        public AxisRange? Get(string axis) => _ranges.TryGetValue(axis, out var r) ? r : null;

        /// <summary>軸の範囲を決める。null なら自動に戻す。</summary>
        public void Set(string axis, AxisRange? range)
        {
            var old = Get(axis);
            if (Nullable.Equals(old, range) && _ranges.ContainsKey(axis))
            {
                return;
            }

            _ranges[axis] = range;
            OnChanged();
        }

        /// <summary>
        /// いくつかの軸の範囲をまとめて決める（null は自動）。変わったときに一度だけ知らせる（マウスのホイールの 1 回で描き直しを 1 回にする。FR-035）。
        /// </summary>
        public void SetRanges(IEnumerable<KeyValuePair<string, AxisRange?>> ranges)
        {
            bool changed = false;
            foreach (var kv in ranges)
            {
                if (_ranges.ContainsKey(kv.Key) && Nullable.Equals(Get(kv.Key), kv.Value))
                {
                    continue;
                }

                _ranges[kv.Key] = kv.Value;
                changed = true;
            }

            if (changed)
            {
                OnChanged();
            }
        }

        /// <summary>指定した軸だけを自動に戻す（グラフをダブルクリックしたとき、そのグラフの軸。FR-035）。</summary>
        public void ResetAxes(params string[] axes)
        {
            if (axes == null || axes.Length == 0)
            {
                ResetAxes();
                return;
            }

            SetRanges(axes.Select(a => new KeyValuePair<string, AxisRange?>(a, null)));
        }

        /// <summary>
        /// 偏差スケールを 1・2・5 の刻み（…1、2、5、10、20、50、100…）で <paramref name="steps"/> 段だけ動かす（FR-035、User Story 4 の受け入れ条件 3）。
        /// 刻みの上にない値（30 など）からは、上なら次に大きい刻み、下なら次に小さい刻みへ動く。
        /// </summary>
        public static double StepDeviationScale(double current, int steps)
        {
            if (!(current > 0) || double.IsInfinity(current))
            {
                current = 1;
            }

            double value = current;
            for (int i = 0; i < Math.Abs(steps); i++)
            {
                value = steps > 0 ? NextOnSequence(value, up: true) : NextOnSequence(value, up: false);
            }

            return value;
        }

        private static readonly double[] Mantissas = { 1, 2, 5 };

        private static double NextOnSequence(double value, bool up)
        {
            int exponent = (int)Math.Floor(Math.Log10(value));
            var candidates = new List<double>();
            for (int e = exponent - 1; e <= exponent + 1; e++)
            {
                foreach (var m in Mantissas)
                {
                    candidates.Add(Math.Round(m * Math.Pow(10, e), 12));
                }
            }

            // 小数の誤差で同じ値を「より大きい」と見なさないよう、相対で少しの幅を持たせる
            double eps = value * 1e-9;
            return up
                ? candidates.Where(c => c > value + eps).Min()
                : candidates.Where(c => c < value - eps).Max();
        }

        /// <summary>すべての軸を自動に戻す（偏差スケールは残す）。</summary>
        public void ResetAxes()
        {
            if (_ranges.Count == 0)
            {
                return;
            }

            _ranges.Clear();
            OnChanged();
        }

        /// <summary>中身を写す（保存した目盛の呼び出しなど）。</summary>
        public void CopyFrom(ScaleState other)
        {
            _ranges.Clear();
            foreach (var kv in other._ranges)
            {
                _ranges[kv.Key] = kv.Value;
            }

            _deviationScale = other._deviationScale;
            _indexAxis = other._indexAxis;
            OnChanged();
        }

        private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
    }
}
