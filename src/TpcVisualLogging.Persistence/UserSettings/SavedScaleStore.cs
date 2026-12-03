using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace TpcVisualLogging.Persistence.UserSettings
{
    /// <summary>軸の範囲（ファイルの形。contracts/state-file.md の scale と同じ）。</summary>
    public sealed class AxisRangeDocument : IEquatable<AxisRangeDocument>
    {
        public AxisRangeDocument(double min, double max)
        {
            Min = min;
            Max = max;
        }

        public double Min { get; }

        public double Max { get; }

        public bool Equals(AxisRangeDocument? other) => other is not null && Min.Equals(other.Min) && Max.Equals(other.Max);

        public override bool Equals(object? obj) => Equals(obj as AxisRangeDocument);

        public override int GetHashCode() => unchecked((Min.GetHashCode() * 397) ^ Max.GetHashCode());

        public override string ToString() => $"[{Min}, {Max}]";
    }

    /// <summary>
    /// 目盛（ファイルの形。contracts/state-file.md の scale）。軸ごとの範囲（null は自動）、真円精度の偏差スケール、直線精度の横軸の選び方。
    /// 画面の目盛（ViewModels の ScaleState）とは、ViewModels の側で写し合う（部品の向き: ViewModels → Persistence）。
    /// </summary>
    public sealed class ScaleDocument
    {
        public ScaleDocument(IReadOnlyDictionary<string, AxisRangeDocument?> axes, double? deviationScale, string? indexAxis)
        {
            Axes = axes ?? new Dictionary<string, AxisRangeDocument?>();
            DeviationScale = deviationScale;
            IndexAxis = indexAxis;
        }

        public IReadOnlyDictionary<string, AxisRangeDocument?> Axes { get; }

        public double? DeviationScale { get; }

        /// <summary>直線精度の L・Ex・Ey の横軸の選び方（"PointNumber" か "RangeIndex"。ない解析は null）。</summary>
        public string? IndexAxis { get; }
    }

    /// <summary>名前を付けて保存した目盛 1 つ（FR-037）。</summary>
    public sealed class SavedScale
    {
        public SavedScale(string name, string analysisKind, ScaleDocument scale)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            AnalysisKind = analysisKind ?? throw new ArgumentNullException(nameof(analysisKind));
            Scale = scale ?? throw new ArgumentNullException(nameof(scale));
        }

        /// <summary>利用者が付ける名前（同じ解析の種類の中で重ならない）。</summary>
        public string Name { get; }

        /// <summary>解析の Id（"Circularity" など）。同じ種類の解析でだけ呼び出せる。</summary>
        public string AnalysisKind { get; }

        public ScaleDocument Scale { get; }
    }

    /// <summary>保存した目盛を読んだ結果。</summary>
    public sealed class SavedScaleLoadResult
    {
        public SavedScaleLoadResult(IReadOnlyList<SavedScale> scales, bool recoveredFromBrokenFile)
        {
            Scales = scales;
            RecoveredFromBrokenFile = recoveredFromBrokenFile;
        }

        public IReadOnlyList<SavedScale> Scales { get; }

        /// <summary>ファイルが壊れていて読めなかった（.bak に名前を変えて、空で始めた）。利用者に知らせる。</summary>
        public bool RecoveredFromBrokenFile { get; }
    }

    /// <summary>
    /// 保存した目盛の置き場所（T091。contracts/user-settings.md の scales.json、research R9、FR-037）。
    /// 既定は <c>%LOCALAPPDATA%\TPCVisualLoggingApp\scales.json</c>。その PC の中だけで使う（ほかの PC との共有は backlog B-005）。
    /// 知らない項目は読み飛ばし、足りない項目は既定の値で補う。壊れていて読めないときは .bak に名前を変えて残し、空で始める。
    /// </summary>
    public sealed class SavedScaleStore
    {
        public const string FileName = "scales.json";

        public const int FormatVersion = 1;

        private const string Auto = "auto";

        public SavedScaleStore(string folder)
        {
            Folder = folder ?? throw new ArgumentNullException(nameof(folder));
        }

        /// <summary>既定の置き場所（%LOCALAPPDATA%\TPCVisualLoggingApp）。</summary>
        public static string DefaultFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TPCVisualLoggingApp");

        public string Folder { get; }

        public string FilePath => Path.Combine(Folder, FileName);

        /// <summary>保存した目盛をすべて読む。ファイルがなければ空。</summary>
        public SavedScaleLoadResult Load()
        {
            if (!File.Exists(FilePath))
            {
                return new SavedScaleLoadResult(Array.Empty<SavedScale>(), false);
            }

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllBytes(FilePath));
                return new SavedScaleLoadResult(ReadScales(doc.RootElement), false);
            }
            catch (Exception e) when (e is JsonException || e is InvalidOperationException || e is FormatException)
            {
                // 壊れていて読めない。.bak に名前を変えて残し、空で始める
                string bak = FilePath + ".bak";
                if (File.Exists(bak))
                {
                    File.Delete(bak);
                }

                File.Move(FilePath, bak);
                return new SavedScaleLoadResult(Array.Empty<SavedScale>(), true);
            }
        }

        /// <summary>同じ解析の種類で同じ名前の目盛があるか。</summary>
        public bool Exists(string analysisKind, string name) =>
            Load().Scales.Any(s => s.AnalysisKind == analysisKind && s.Name == name);

        /// <summary>目盛を保存する。同じ解析の種類で同じ名前があれば上書きする（上書きするかは画面で確かめる）。</summary>
        public void Upsert(SavedScale scale)
        {
            if (scale == null)
            {
                throw new ArgumentNullException(nameof(scale));
            }

            var list = Load().Scales.Where(s => !(s.AnalysisKind == scale.AnalysisKind && s.Name == scale.Name)).ToList();
            list.Add(scale);
            Save(list);
        }

        /// <summary>保存した目盛を書く（UTF-8、BOM なし）。</summary>
        public void Save(IEnumerable<SavedScale> scales)
        {
            Directory.CreateDirectory(Folder);
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                w.WriteStartObject();
                w.WriteNumber("formatVersion", FormatVersion);
                w.WriteStartArray("scales");
                foreach (var s in scales)
                {
                    w.WriteStartObject();
                    w.WriteString("name", s.Name);
                    w.WriteString("analysisKind", s.AnalysisKind);
                    w.WritePropertyName("scale");
                    WriteScale(w, s.Scale);
                    w.WriteEndObject();
                }

                w.WriteEndArray();
                w.WriteEndObject();
            }

            // 書いている途中で止まっても前のファイルが壊れないよう、別の名前に書いてから置き換える
            string temp = FilePath + ".tmp";
            File.WriteAllBytes(temp, stream.ToArray());
            if (File.Exists(FilePath))
            {
                File.Delete(FilePath);
            }

            File.Move(temp, FilePath);
        }

        /// <summary>目盛を JSON に書く（状態のファイル（US5）でも同じ形を使う）。</summary>
        public static void WriteScale(Utf8JsonWriter w, ScaleDocument scale)
        {
            w.WriteStartObject();
            w.WriteStartObject("axes");
            foreach (var kv in scale.Axes)
            {
                if (kv.Value == null)
                {
                    w.WriteString(kv.Key, Auto);
                }
                else
                {
                    w.WriteStartObject(kv.Key);
                    w.WriteNumber("min", kv.Value.Min);
                    w.WriteNumber("max", kv.Value.Max);
                    w.WriteEndObject();
                }
            }

            w.WriteEndObject();
            if (scale.DeviationScale.HasValue)
            {
                w.WriteNumber("deviationScale", scale.DeviationScale.Value);
            }

            if (scale.IndexAxis != null)
            {
                w.WriteString("indexAxis", scale.IndexAxis);
            }

            w.WriteEndObject();
        }

        /// <summary>目盛を JSON から読む。知らない項目は読み飛ばし、足りない項目は既定の値（自動、なし）。</summary>
        public static ScaleDocument ReadScale(JsonElement e)
        {
            var axes = new Dictionary<string, AxisRangeDocument?>(StringComparer.Ordinal);
            double? deviation = null;
            string? indexAxis = null;
            if (e.ValueKind != JsonValueKind.Object)
            {
                return new ScaleDocument(axes, null, null);
            }

            if (e.TryGetProperty("axes", out var a) && a.ValueKind == JsonValueKind.Object)
            {
                foreach (var p in a.EnumerateObject())
                {
                    if (p.Value.ValueKind == JsonValueKind.Object &&
                        p.Value.TryGetProperty("min", out var min) && min.ValueKind == JsonValueKind.Number &&
                        p.Value.TryGetProperty("max", out var max) && max.ValueKind == JsonValueKind.Number)
                    {
                        axes[p.Name] = new AxisRangeDocument(min.GetDouble(), max.GetDouble());
                    }
                    else
                    {
                        // "auto" か、読めない形は自動
                        axes[p.Name] = null;
                    }
                }
            }

            if (e.TryGetProperty("deviationScale", out var d) && d.ValueKind == JsonValueKind.Number)
            {
                deviation = d.GetDouble();
            }

            if (e.TryGetProperty("indexAxis", out var i) && i.ValueKind == JsonValueKind.String)
            {
                indexAxis = i.GetString();
            }

            return new ScaleDocument(axes, deviation, indexAxis);
        }

        private static IReadOnlyList<SavedScale> ReadScales(JsonElement root)
        {
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("scales.json の一番外が JSON のオブジェクトでない。");
            }

            var result = new List<SavedScale>();
            if (!root.TryGetProperty("scales", out var scales) || scales.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (var item in scales.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object ||
                    !item.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String ||
                    !item.TryGetProperty("analysisKind", out var kind) || kind.ValueKind != JsonValueKind.String)
                {
                    // 名前か種類のない項目は使えないので読み飛ばす
                    continue;
                }

                var scale = item.TryGetProperty("scale", out var s)
                    ? ReadScale(s)
                    : new ScaleDocument(new Dictionary<string, AxisRangeDocument?>(), null, null);
                result.Add(new SavedScale(name.GetString()!, kind.GetString()!, scale));
            }

            return result;
        }
    }
}
