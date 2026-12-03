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
    /// 軸の名前ごとに範囲か「自動」（null。初めの表示範囲）を持つ。範囲はグラフの上のマウスで変える（FR-035、ADR-019）。
    /// 真円精度は偏差スケールも持つ。偏差スケールは解析の設定の並びで入れるが、変えたらすぐ描き直す（計算し直さない）ので、
    /// 目盛と同じくここに持ち、比べるときは共通にする（FR-022、FR-027）。
    /// 比べるときは、2 つのデータで 1 つの ScaleState を共有する（FR-033）。
    /// </summary>
    public sealed class ScaleState
    {
        private readonly Dictionary<string, AxisRange?> _ranges = new Dictionary<string, AxisRange?>(StringComparer.Ordinal);
        private double? _deviationScale;
        private bool _isDeviationScaleUserSet;
        private IndexAxisMode _indexAxis = IndexAxisMode.PointNumber;

        /// <summary>範囲や偏差スケールが変わった。</summary>
        public event EventHandler? Changed;

        public IReadOnlyDictionary<string, AxisRange?> Ranges => _ranges;

        /// <summary>
        /// 真円精度の偏差スケール（それ以外の解析と、まだ決めていないときは null）。
        /// ここに入れるのは利用者が決めた値（入力欄、Ctrl + ホイール、「データに合わせる」）で、入れると <see cref="IsDeviationScaleUserSet"/> が true になる。
        /// </summary>
        public double? DeviationScale
        {
            get => _deviationScale;
            set
            {
                if (value.HasValue && !(value.Value > 0))
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "偏差スケールは 0 より大きくする。");
                }

                _isDeviationScaleUserSet = true;
                if (_deviationScale != value)
                {
                    _deviationScale = value;
                    OnChanged();
                }
            }
        }

        /// <summary>偏差スケールを利用者が決めたか（決めたあとは、半径を変えても初期値で上書きしない。FR-022）。</summary>
        public bool IsDeviationScaleUserSet => _isDeviationScaleUserSet;

        /// <summary>
        /// 偏差スケールの初期値（半径 ÷ 1000。半径が空なら null）を入れる。利用者がもう決めていれば何もしない（FR-022、ADR-019）。
        /// </summary>
        public void SuggestDeviationScale(double? value)
        {
            if (_isDeviationScaleUserSet)
            {
                return;
            }

            if (value.HasValue && !(value.Value > 0))
            {
                value = null;
            }

            if (_deviationScale != value)
            {
                _deviationScale = value;
                OnChanged();
            }
        }

        /// <summary>
        /// 利用者が偏差スケールの入力欄を空にした。まだ決めていないのと同じ扱いに戻す（次に半径を変えたら初期値を入れる）。
        /// </summary>
        public void ClearDeviationScale()
        {
            _isDeviationScaleUserSet = false;
            if (_deviationScale.HasValue)
            {
                _deviationScale = null;
                OnChanged();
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

        /// <summary>指定した軸だけを初めの表示範囲（自動）に戻す（グラフをダブルクリックしたとき、そのグラフの軸。FR-035）。</summary>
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

        /// <summary>
        /// 1・2・5 の刻み（…0.5、1、2、5、10、20、50…）で、<paramref name="value"/> 以上の最小の値（偏差スケールの「データに合わせる」。FR-022）。
        /// 0 以下や数値でなければ NaN。
        /// </summary>
        public static double CeilTo125(double value)
        {
            if (!(value > 0) || double.IsInfinity(value))
            {
                return double.NaN;
            }

            int exponent = (int)Math.Floor(Math.Log10(value));
            for (int e = exponent - 1; e <= exponent + 1; e++)
            {
                foreach (var m in Mantissas)
                {
                    double candidate = Math.Round(m * Math.Pow(10, e), 12);

                    // 小数の誤差で、刻みの上の値（20 など）を次の刻みへ上げないよう、相対で少しの幅を持たせる
                    if (candidate >= value * (1 - 1e-12))
                    {
                        return candidate;
                    }
                }
            }

            return double.NaN;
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

        /// <summary>すべての軸を初めの表示範囲（自動）に戻す（帯の「表示範囲を元に戻す」。偏差スケールは解析の設定なので残す）。</summary>
        public void ResetAxes()
        {
            if (_ranges.Count == 0)
            {
                return;
            }

            _ranges.Clear();
            OnChanged();
        }

        /// <summary>中身を写す（状態のファイルから開くときなど）。</summary>
        public void CopyFrom(ScaleState other)
        {
            _ranges.Clear();
            foreach (var kv in other._ranges)
            {
                _ranges[kv.Key] = kv.Value;
            }

            _deviationScale = other._deviationScale;
            _isDeviationScaleUserSet = other._isDeviationScaleUserSet;
            _indexAxis = other._indexAxis;
            OnChanged();
        }

        private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
    }
}
