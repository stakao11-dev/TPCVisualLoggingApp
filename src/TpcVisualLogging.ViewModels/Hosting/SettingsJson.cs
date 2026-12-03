using System;
using System.IO;
using System.Text.Json;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>
    /// 解析の設定を状態のファイルの JSON にする補助（T104。<see cref="IAnalysisModule.SaveSettings"/> / <see cref="IAnalysisModule.LoadSettings"/>）。
    /// 数値は言語によらない JSON の数値（入力欄の文字ではなく値）で持つので、英語の画面で保存したファイルを日本語の画面で開ける。
    /// </summary>
    public static class SettingsJson
    {
        public const string InputSettings = "inputSettings";
        public const string AppliedSettings = "appliedSettings";

        /// <summary>
        /// <c>{ "inputSettings": …, "appliedSettings": … }</c> を作る。<paramref name="writeApplied"/> が null なら appliedSettings は null。
        /// </summary>
        public static JsonElement Build(Action<Utf8JsonWriter> writeInput, Action<Utf8JsonWriter>? writeApplied)
        {
            using var ms = new MemoryStream();
            using (var w = new Utf8JsonWriter(ms))
            {
                w.WriteStartObject();
                w.WritePropertyName(InputSettings);
                w.WriteStartObject();
                writeInput(w);
                w.WriteEndObject();
                w.WritePropertyName(AppliedSettings);
                if (writeApplied == null)
                {
                    w.WriteNullValue();
                }
                else
                {
                    w.WriteStartObject();
                    writeApplied(w);
                    w.WriteEndObject();
                }

                w.WriteEndObject();
            }

            using var doc = JsonDocument.Parse(ms.ToArray());
            return doc.RootElement.Clone();
        }

        /// <summary>数値を書く。NaN や無限大（読めない入力欄）は null にする。</summary>
        public static void WriteNumber(Utf8JsonWriter w, string name, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                w.WriteNull(name);
            }
            else
            {
                w.WriteNumber(name, value);
            }
        }

        /// <summary>整数を書く。null は null。</summary>
        public static void WriteInt(Utf8JsonWriter w, string name, int? value)
        {
            if (value.HasValue)
            {
                w.WriteNumber(name, value.Value);
            }
            else
            {
                w.WriteNull(name);
            }
        }

        /// <summary>入力欄の設定（なければ空のオブジェクトと同じ扱いになる null）。</summary>
        public static JsonElement? Input(JsonElement settings) => Child(settings, InputSettings);

        /// <summary>計算に使った設定（まだ計算していなければ null）。</summary>
        public static JsonElement? Applied(JsonElement settings) => Child(settings, AppliedSettings);

        private static JsonElement? Child(JsonElement settings, string name) =>
            settings.ValueKind == JsonValueKind.Object && settings.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object ? v : (JsonElement?)null;

        /// <summary>数値の項目。ない、数値でなければ null。</summary>
        public static double? Number(JsonElement? obj, string name) =>
            obj is JsonElement o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out double d) ? d : (double?)null;

        /// <summary>整数の項目。ない、整数でなければ null。</summary>
        public static int? Int(JsonElement? obj, string name) =>
            obj is JsonElement o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i) ? i : (int?)null;

        /// <summary>文字の項目。ない、文字でなければ null。</summary>
        public static string? String(JsonElement? obj, string name) =>
            obj is JsonElement o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        /// <summary>入力欄に出す文字（値がなければ空）。</summary>
        public static string ToText(double? value) => value.HasValue ? Text.FormatNumber(value.Value) : string.Empty;

        /// <summary>入力欄に出す文字（値がなければ空）。</summary>
        public static string ToText(int? value) => value.HasValue ? Text.FormatNumber(value.Value) : string.Empty;
    }
}
