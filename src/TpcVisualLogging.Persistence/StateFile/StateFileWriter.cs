using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;

namespace TpcVisualLogging.Persistence.StateFile
{
    /// <summary>保存したときの情報（manifest.json に書く）。</summary>
    public sealed class StateFileWriteInfo
    {
        public StateFileWriteInfo(string uiLanguage, DateTimeOffset savedAt, string appVersion)
        {
            UiLanguage = uiLanguage ?? string.Empty;
            SavedAt = savedAt;
            AppVersion = appVersion ?? string.Empty;
        }

        /// <summary>画面の言語（"ja" か "en"）。データの CSV の説明行の項目名もこの言語で書く（ADR-012）。</summary>
        public string UiLanguage { get; }

        public DateTimeOffset SavedAt { get; }

        public string AppVersion { get; }
    }

    /// <summary>
    /// 状態のファイルを書く（T103。contracts/state-file.md、FR-039〜FR-041、research R6）。
    /// 中身は ZIP（Deflate）: manifest.json、session.json、data/&lt;データの Id&gt;.csv。
    /// </summary>
    public static class StateFileWriter
    {
        public const string AppName = "TPCVisualLoggingApp";

        /// <summary>
        /// ファイルに書く。いったん同じフォルダの一時ファイルに書いてから置き換えるので、途中で失敗しても前のファイルは壊れない。
        /// 書けなければ例外（IOException、UnauthorizedAccessException など）を投げる。
        /// </summary>
        public static void Write(string path, StateFileKind kind, SessionDocument session, IEnumerable<Dataset> datasets, StateFileWriteInfo info)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("保存先を指定する。", nameof(path));
            }

            string full = Path.GetFullPath(path);
            string temp = full + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    Write(stream, kind, session, datasets, info);
                }

                if (File.Exists(full))
                {
                    File.Replace(temp, full, null);
                }
                else
                {
                    File.Move(temp, full);
                }
            }
            finally
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }
            }
        }

        /// <summary>
        /// ストリームに書く（ストリームは閉じない）。<paramref name="session"/> の <see cref="SessionDocument.Datasets"/> は、
        /// <paramref name="datasets"/> から作り直す（データは 1 回ずつ）。
        /// </summary>
        public static void Write(Stream output, StateFileKind kind, SessionDocument session, IEnumerable<Dataset> datasets, StateFileWriteInfo info)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            var distinct = new List<Dataset>();
            foreach (var d in datasets ?? Enumerable.Empty<Dataset>())
            {
                if (!distinct.Any(x => x.Id == d.Id))
                {
                    distinct.Add(d);
                }
            }

            var files = new List<string> { StateFileFormat.SessionEntry };
            var datasetDocs = new List<DatasetDocument>();
            foreach (var d in distinct)
            {
                string dataFile = "data/" + d.Id.ToString() + ".csv";
                datasetDocs.Add(DatasetDocument.From(d, dataFile));
                files.Add(dataFile);
            }

            session.Datasets = datasetDocs;
            session.Analyses ??= new List<AnalysisDocument>();

            var manifest = new Manifest
            {
                FormatVersion = StateFileFormat.CurrentVersion,
                Kind = StateFileFormat.KindName(kind),
                CreatedBy = new CreatedByDocument { App = AppName, Version = info.AppVersion },
                SavedAt = info.SavedAt.ToString("yyyy-MM-dd'T'HH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture),
                UiLanguage = info.UiLanguage,
                Files = files,
            };

            using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: Encoding.UTF8);
            WriteJson(zip, StateFileFormat.ManifestEntry, manifest);
            WriteJson(zip, StateFileFormat.SessionEntry, session);
            for (int i = 0; i < distinct.Count; i++)
            {
                var entry = zip.CreateEntry(datasetDocs[i].DataFile!, CompressionLevel.Optimal);
                using var s = entry.Open();
                DataCsvWriter.Write(distinct[i], s, info.UiLanguage);
            }
        }

        private static void WriteJson<T>(ZipArchive zip, string name, T value)
        {
            var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            using var s = entry.Open();
            // 日本語の名前（ファイル名、説明行）を \uXXXX にせず、そのまま読める形で書く
            using var writer = new Utf8JsonWriter(s, new JsonWriterOptions
            {
                Indented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All),
            });
            JsonSerializer.Serialize(writer, value, StateFileFormat.JsonOptions);
            writer.Flush();
        }
    }
}
