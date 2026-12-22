using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using TpcVisualLogging.Data;

namespace TpcVisualLogging.Persistence.StateFile
{
    /// <summary>session.json（contracts/state-file.md）。</summary>
    public sealed class SessionDocument
    {
        public List<DatasetDocument>? Datasets { get; set; }

        public List<AnalysisDocument>? Analyses { get; set; }

        public string? SelectedAnalysisId { get; set; }
    }

    /// <summary>1 つのデータ（値の本体は <see cref="DataFile"/> の CSV）。</summary>
    public sealed class DatasetDocument
    {
        public string? Id { get; set; }

        public string? DisplayName { get; set; }

        public string? SourceFileName { get; set; }

        public string? SourceFormat { get; set; }

        public List<string>? HeaderLines { get; set; }

        public string? DataFile { get; set; }

        public List<ColumnDocument>? Columns { get; set; }

        /// <summary>データから書く項目を作る。</summary>
        public static DatasetDocument From(Dataset dataset, string dataFile) => new DatasetDocument
        {
            Id = dataset.Id.ToString(),
            DisplayName = dataset.DisplayName,
            SourceFileName = dataset.SourceFileName,
            SourceFormat = dataset.SourceFormat.ToString(),
            HeaderLines = dataset.HeaderLines.ToList(),
            DataFile = dataFile,
            Columns = dataset.Columns.Select(c => new ColumnDocument
            {
                Index = c.Index,
                HeaderText = c.HeaderText,
                ValueKind = c.ValueKind.ToString(),
                Role = RoleDocument.From(c.Role),
                RoleEditedByUser = c.RoleEditedByUser,
            }).ToList(),
        };
    }

    public sealed class ColumnDocument
    {
        public int? Index { get; set; }

        public string? HeaderText { get; set; }

        public string? ValueKind { get; set; }

        public RoleDocument? Role { get; set; }

        public bool? RoleEditedByUser { get; set; }
    }

    /// <summary>列の役割。<c>item</c> は contracts/data-csv.md の項目の名前（<see cref="ItemKind"/>）。</summary>
    public sealed class RoleDocument
    {
        public string? Item { get; set; }

        public int? Task { get; set; }

        public int? Axis { get; set; }

        /// <summary>Item が Unknown のときの元の項目名。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? UnknownItemName { get; set; }

        public static RoleDocument From(ColumnRole role) => new RoleDocument
        {
            Item = role.Item.ToString(),
            Task = role.Task,
            Axis = role.Axis,
            UnknownItemName = role.Item == ItemKind.Unknown ? role.UnknownItemName : null,
        };

        /// <summary>
        /// 役割に戻す。知らない項目の名前（新しい版で足された項目など）は「不明な項目」とし、その名前を残す。
        /// </summary>
        public ColumnRole ToRole()
        {
            if (Item != null && Enum.TryParse(Item, ignoreCase: false, out ItemKind kind) && Enum.IsDefined(typeof(ItemKind), kind))
            {
                return new ColumnRole(kind, Task, Axis, kind == ItemKind.Unknown ? UnknownItemName : null);
            }

            return new ColumnRole(ItemKind.Unknown, Task, Axis, UnknownItemName ?? Item);
        }
    }

    /// <summary>1 つの解析のタブ。</summary>
    public sealed class AnalysisDocument
    {
        public string? Id { get; set; }

        /// <summary>解析の Id（<c>ServoResponse</c> など）。</summary>
        public string? Kind { get; set; }

        /// <summary>主のデータに対する解析。まだデータを読み込んでいないタブは null。</summary>
        public TargetDocument? Primary { get; set; }

        /// <summary>このタブが主の比べる組（なければ null）。</summary>
        public ComparisonDocument? Comparison { get; set; }

        public ScaleDocument? Scale { get; set; }
    }

    /// <summary>1 つのデータに対する解析（data-model §3 の AnalysisTarget）。</summary>
    public sealed class TargetDocument
    {
        public string? DatasetId { get; set; }

        /// <summary>解析に使う列（枠の名前 → 0 始まりの列の番号。選んでいなければ null）。</summary>
        public Dictionary<string, int?>? Columns { get; set; }

        /// <summary>入力欄の設定（項目は解析ごと。contracts/analysis-module.md）。</summary>
        public JsonElement? InputSettings { get; set; }

        /// <summary>今のグラフの計算に使った設定（まだ計算していなければ null）。</summary>
        public JsonElement? AppliedSettings { get; set; }

        /// <summary>
        /// 今のグラフの計算に使った列（<see cref="Columns"/> と違うときのため。ないときは <see cref="Columns"/> と同じとみなす）。
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<string, int?>? AppliedColumns { get; set; }

        /// <summary>最後に計算した日時（ISO 8601）。</summary>
        public string? LastAnalyzedAt { get; set; }

        public static string FormatTime(DateTime time) =>
            new DateTimeOffset(time).ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture);

        public static DateTime? ParseTime(string? text) =>
            DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.LocalDateTime : (DateTime?)null;
    }

    /// <summary>比べる組（ADR-018）。</summary>
    public sealed class ComparisonDocument
    {
        public string? SecondaryAnalysisId { get; set; }

        /// <summary><c>SideBySide</c> か <c>Overlay</c>。</summary>
        public string? Mode { get; set; }

        public OffsetsDocument? Offsets { get; set; }
    }

    /// <summary>横軸のずらし量（FR-034a）。</summary>
    public sealed class OffsetsDocument
    {
        public double? Primary { get; set; }

        public double? Secondary { get; set; }
    }

    /// <summary>目盛（data-model §3 の ScaleState）。</summary>
    public sealed class ScaleDocument
    {
        /// <summary>軸の名前 → 範囲か <c>"auto"</c>。</summary>
        public Dictionary<string, AxisValueDocument>? Axes { get; set; }

        /// <summary>真円精度の偏差スケール（ほかの解析と、まだ決めていないときは書かない）。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? DeviationScale { get; set; }

        /// <summary>直線精度の L・Ex・Ey の横軸の選び方（<c>PointNumber</c> か <c>RangeIndex</c>。ないときは <c>PointNumber</c>）。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? IndexAxis { get; set; }
    }

    /// <summary>軸の範囲（<c>{ "min": …, "max": … }</c>）か「自動」（<c>"auto"</c>）。</summary>
    [JsonConverter(typeof(AxisValueConverter))]
    public sealed class AxisValueDocument
    {
        public static AxisValueDocument Auto { get; } = new AxisValueDocument();

        public double? Min { get; set; }

        public double? Max { get; set; }

        /// <summary>範囲を決めていない（自動）。</summary>
        public bool IsAuto => !Min.HasValue || !Max.HasValue || !(Min.Value < Max.Value);
    }

    /// <summary><see cref="AxisValueDocument"/> を <c>"auto"</c> か <c>{min, max}</c> で読み書きする。知らない形は「自動」とみなす。</summary>
    public sealed class AxisValueConverter : JsonConverter<AxisValueDocument>
    {
        public override AxisValueDocument Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                    var result = new AxisValueDocument();
                    while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                    {
                        if (reader.TokenType != JsonTokenType.PropertyName)
                        {
                            throw new JsonException();
                        }

                        string name = reader.GetString() ?? string.Empty;
                        reader.Read();
                        if (reader.TokenType == JsonTokenType.Number && string.Equals(name, "min", StringComparison.Ordinal))
                        {
                            result.Min = reader.GetDouble();
                        }
                        else if (reader.TokenType == JsonTokenType.Number && string.Equals(name, "max", StringComparison.Ordinal))
                        {
                            result.Max = reader.GetDouble();
                        }
                        else
                        {
                            reader.Skip();
                        }
                    }

                    return result;
                case JsonTokenType.StartArray:
                    reader.Skip();
                    return new AxisValueDocument();
                default:
                    // "auto"、null、知らない値
                    return new AxisValueDocument();
            }
        }

        public override void Write(Utf8JsonWriter writer, AxisValueDocument value, JsonSerializerOptions options)
        {
            if (value == null || value.IsAuto)
            {
                writer.WriteStringValue("auto");
                return;
            }

            writer.WriteStartObject();
            writer.WriteNumber("min", value.Min!.Value);
            writer.WriteNumber("max", value.Max!.Value);
            writer.WriteEndObject();
        }
    }
}
