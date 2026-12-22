using System;
using System.Collections.Generic;
using System.Text.Json;

namespace TpcVisualLogging.Persistence.StateFile
{
    /// <summary>状態のファイルの種類（contracts/state-file.md「種類」）。</summary>
    public enum StateFileKind
    {
        /// <summary>作業全体（<c>.tpcvw</c>）。開くと今の作業を置き換える。</summary>
        Workspace,

        /// <summary>解析ごと（<c>.tpcva</c>）。開くと今の作業に加える。</summary>
        Analysis,
    }

    /// <summary>形式の決まり（版、拡張子、kind の名前）。</summary>
    public static class StateFileFormat
    {
        /// <summary>この版のアプリが書く形式の版（FR-040）。</summary>
        public const int CurrentVersion = 1;

        public const string WorkspaceExtension = ".tpcvw";

        public const string AnalysisExtension = ".tpcva";

        public const string ManifestEntry = "manifest.json";

        public const string SessionEntry = "session.json";

        public static string KindName(StateFileKind kind) => kind == StateFileKind.Workspace ? "workspace" : "analysis";

        public static string ExtensionOf(StateFileKind kind) => kind == StateFileKind.Workspace ? WorkspaceExtension : AnalysisExtension;

        /// <summary>拡張子から種類を決める。どちらでもなければ null。</summary>
        public static StateFileKind? KindFromExtension(string? path)
        {
            string ext = System.IO.Path.GetExtension(path ?? string.Empty);
            if (string.Equals(ext, WorkspaceExtension, StringComparison.OrdinalIgnoreCase))
            {
                return StateFileKind.Workspace;
            }

            if (string.Equals(ext, AnalysisExtension, StringComparison.OrdinalIgnoreCase))
            {
                return StateFileKind.Analysis;
            }

            return null;
        }

        internal static StateFileKind? ParseKind(string? name)
        {
            if (string.Equals(name, "workspace", StringComparison.Ordinal))
            {
                return StateFileKind.Workspace;
            }

            if (string.Equals(name, "analysis", StringComparison.Ordinal))
            {
                return StateFileKind.Analysis;
            }

            return null;
        }

        /// <summary>
        /// JSON の読み書きの設定。項目名は camelCase。知らない項目は読み飛ばす（System.Text.Json の既定）。
        /// 数値は丸めずに書く（R10）。
        /// </summary>
        public static JsonSerializerOptions JsonOptions { get; } = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = null,
            WriteIndented = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
    }

    /// <summary>manifest.json（contracts/state-file.md）。</summary>
    public sealed class Manifest
    {
        /// <summary>形式の版（必須）。</summary>
        public int? FormatVersion { get; set; }

        /// <summary><c>workspace</c> か <c>analysis</c>（必須）。</summary>
        public string? Kind { get; set; }

        public CreatedByDocument? CreatedBy { get; set; }

        /// <summary>保存した日時（ISO 8601）。</summary>
        public string? SavedAt { get; set; }

        /// <summary>保存したときの画面の言語（情報だけ。読むときには使わない）。</summary>
        public string? UiLanguage { get; set; }

        /// <summary>入っているファイルの一覧（必須）。</summary>
        public List<string>? Files { get; set; }
    }

    public sealed class CreatedByDocument
    {
        public string? App { get; set; }

        public string? Version { get; set; }
    }
}
