using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using TpcVisualLogging.Data;
using TpcVisualLogging.Data.Csv;

namespace TpcVisualLogging.Persistence.StateFile
{
    /// <summary>状態のファイルを開けなかった理由（contracts/state-file.md「壊れたファイル」）。</summary>
    public enum StateFileErrorKind
    {
        /// <summary>ファイルを読めない（ない、使われている、など）。</summary>
        Unreadable,

        /// <summary>ZIP として開けない。</summary>
        NotZip,

        /// <summary>manifest.json がない。</summary>
        MissingManifest,

        /// <summary>manifest.json が読めない、必須の項目がない。</summary>
        InvalidManifest,

        /// <summary>manifest.json の files にあるファイル（または session.json が指すデータの CSV）が ZIP にない。</summary>
        MissingFile,

        /// <summary>session.json がない、読めない、必須の項目がない。</summary>
        InvalidSession,

        /// <summary>データの CSV が読み込めない（data-csv.md の検査に通らない）、列の情報と合わない。</summary>
        InvalidData,
    }

    /// <summary>状態のファイルを読んだ結果。</summary>
    public sealed class StateFileReadResult
    {
        private StateFileReadResult()
        {
        }

        public bool IsSuccess => Error == null;

        public StateFileErrorKind? Error { get; private set; }

        /// <summary>理由の詳しいこと（ないファイルの名前など）。</summary>
        public string Detail { get; private set; } = string.Empty;

        public StateFileKind Kind { get; private set; }

        public int FormatVersion { get; private set; }

        /// <summary>このアプリの知っている版より新しい版で保存された（知らない項目は使っていない。FR-040）。</summary>
        public bool IsNewerVersion => FormatVersion > StateFileFormat.CurrentVersion;

        public SessionDocument Session { get; private set; } = new SessionDocument();

        /// <summary>データ（session.json の datasets の id → データ）。</summary>
        public IReadOnlyDictionary<string, Dataset> Datasets { get; private set; } = new Dictionary<string, Dataset>();

        internal static StateFileReadResult Fail(StateFileErrorKind error, string detail = "") =>
            new StateFileReadResult { Error = error, Detail = detail ?? string.Empty };

        internal static StateFileReadResult Success(StateFileKind kind, int version, SessionDocument session, IReadOnlyDictionary<string, Dataset> datasets) =>
            new StateFileReadResult { Kind = kind, FormatVersion = version, Session = session, Datasets = datasets };
    }

    /// <summary>
    /// 状態のファイルを読む（T103。contracts/state-file.md「版の扱い」「壊れたファイル」、FR-040）。
    /// 知らない項目は読み飛ばし、足りない項目は既定の値で補う。必須の項目やデータの本体が足りなければ、開かずに理由を返す。
    /// 開ける部分だけを、知らせずに開くことはしない（spec の Edge Cases）。例外は投げず、理由を返す。
    /// </summary>
    public static class StateFileReader
    {
        public static StateFileReadResult Read(string path)
        {
            FileStream stream;
            try
            {
                stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return StateFileReadResult.Fail(StateFileErrorKind.Unreadable, e.Message);
            }

            using (stream)
            {
                return Read(stream);
            }
        }

        public static StateFileReadResult Read(Stream stream)
        {
            ZipArchive zip;
            try
            {
                zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException || e is IOException)
            {
                return StateFileReadResult.Fail(StateFileErrorKind.NotZip);
            }

            using (zip)
            {
                try
                {
                    return ReadZip(zip);
                }
                catch (InvalidDataException)
                {
                    // ZIP の中身が壊れている（展開できない）
                    return StateFileReadResult.Fail(StateFileErrorKind.NotZip);
                }
            }
        }

        private static StateFileReadResult ReadZip(ZipArchive zip)
        {
            var manifestEntry = zip.GetEntry(StateFileFormat.ManifestEntry);
            if (manifestEntry == null)
            {
                return StateFileReadResult.Fail(StateFileErrorKind.MissingManifest);
            }

            Manifest? manifest = ReadJson<Manifest>(manifestEntry);
            var kind = StateFileFormat.ParseKind(manifest?.Kind);
            if (manifest?.FormatVersion == null || manifest.FormatVersion.Value < 1 || kind == null || manifest.Files == null)
            {
                return StateFileReadResult.Fail(StateFileErrorKind.InvalidManifest);
            }

            foreach (var f in manifest.Files)
            {
                if (string.IsNullOrEmpty(f) || zip.GetEntry(f) == null)
                {
                    return StateFileReadResult.Fail(StateFileErrorKind.MissingFile, f ?? string.Empty);
                }
            }

            var sessionEntry = zip.GetEntry(StateFileFormat.SessionEntry);
            SessionDocument? session = sessionEntry == null ? null : ReadJson<SessionDocument>(sessionEntry);
            if (session == null)
            {
                return StateFileReadResult.Fail(StateFileErrorKind.InvalidSession);
            }

            session.Datasets ??= new List<DatasetDocument>();
            session.Analyses ??= new List<AnalysisDocument>();

            var datasets = new Dictionary<string, Dataset>(StringComparer.OrdinalIgnoreCase);
            foreach (var doc in session.Datasets)
            {
                if (doc == null || !Guid.TryParse(doc.Id, out var id) || string.IsNullOrEmpty(doc.DataFile) || datasets.ContainsKey(doc.Id!))
                {
                    return StateFileReadResult.Fail(StateFileErrorKind.InvalidSession);
                }

                var entry = zip.GetEntry(doc.DataFile);
                if (entry == null)
                {
                    return StateFileReadResult.Fail(StateFileErrorKind.MissingFile, doc.DataFile!);
                }

                var dataset = ReadDataset(entry, doc, id);
                if (dataset == null)
                {
                    return StateFileReadResult.Fail(StateFileErrorKind.InvalidData, doc.SourceFileName ?? doc.DataFile!);
                }

                datasets[doc.Id!] = dataset;
            }

            foreach (var analysis in session.Analyses)
            {
                if (analysis == null || string.IsNullOrEmpty(analysis.Id) || string.IsNullOrEmpty(analysis.Kind))
                {
                    return StateFileReadResult.Fail(StateFileErrorKind.InvalidSession);
                }

                if (analysis.Primary != null && (analysis.Primary.DatasetId == null || !datasets.ContainsKey(analysis.Primary.DatasetId)))
                {
                    return StateFileReadResult.Fail(StateFileErrorKind.InvalidSession);
                }
            }

            return StateFileReadResult.Success(kind.Value, manifest.FormatVersion.Value, session, datasets);
        }

        private static T? ReadJson<T>(ZipArchiveEntry entry)
            where T : class
        {
            try
            {
                using var s = entry.Open();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                var bytes = ms.ToArray();

                // BOM 付きで書かれた JSON も読めるようにする
                int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
                return JsonSerializer.Deserialize<T>(new ReadOnlySpan<byte>(bytes, start, bytes.Length - start), StateFileFormat.JsonOptions);
            }
            catch (JsonException)
            {
                return null;
            }
            catch (NotSupportedException)
            {
                return null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        /// <summary>
        /// データの CSV を読み、session.json の列の情報（説明行の文字、列の役割、直した印）を戻す。
        /// 列の役割は session.json を正とする（説明行からの見分けは使わない。利用者が直した役割を保つため。contracts/data-csv.md）。
        /// 読めない、列の数や型が合わなければ null。
        /// </summary>
        private static Dataset? ReadDataset(ZipArchiveEntry entry, DatasetDocument doc, Guid id)
        {
            // ZIP の中のストリームは位置を戻せないので、BOM で文字コードを判定できるよう、いったんメモリに写す
            using var ms = new MemoryStream();
            using (var s = entry.Open())
            {
                s.CopyTo(ms);
            }

            ms.Position = 0;
            string sourceName = !string.IsNullOrEmpty(doc.SourceFileName) ? doc.SourceFileName! : Path.GetFileName(doc.DataFile!);
            var imported = CsvImporter.Import(ms, sourceName, null, CancellationToken.None);
            if (!imported.IsSuccess || imported.Dataset == null)
            {
                return null;
            }

            var csv = imported.Dataset;
            var columnDocs = doc.Columns ?? new List<ColumnDocument>();
            if (columnDocs.Count > 0 && columnDocs.Count != csv.Columns.Count)
            {
                return null;
            }

            var columns = new List<Column>(csv.Columns.Count);
            for (int i = 0; i < csv.Columns.Count; i++)
            {
                var source = csv.Columns[i];
                var cd = columnDocs.FirstOrDefault(c => c?.Index == i) ?? (i < columnDocs.Count && columnDocs[i]?.Index == null ? columnDocs[i] : null);
                if (columnDocs.Count > 0 && cd == null)
                {
                    return null;
                }

                if (cd?.ValueKind != null &&
                    (!Enum.TryParse(cd.ValueKind, out ValueKind kind) || kind != source.ValueKind))
                {
                    return null;
                }

                var role = cd?.Role?.ToRole() ?? source.Role;
                string? headerText = cd != null ? cd.HeaderText : source.HeaderText;
                var column = source.ValueKind switch
                {
                    ValueKind.Hex => Column.FromHex(i, headerText, role, source.HexValues!),
                    ValueKind.Time => Column.FromTimes(i, headerText, role, source.Times!),
                    _ => Column.FromDecimals(i, headerText, role, source.Decimals!),
                };
                column.RestoreRole(role, cd?.RoleEditedByUser ?? false);
                columns.Add(column);
            }

            var format = doc.SourceFormat != null && Enum.TryParse(doc.SourceFormat, out SourceFormat f) && Enum.IsDefined(typeof(SourceFormat), f)
                ? f
                : csv.SourceFormat;
            var dataset = new Dataset(id, sourceName, format, doc.HeaderLines ?? new List<string>(), columns);
            if (!string.IsNullOrEmpty(doc.DisplayName))
            {
                dataset.DisplayName = doc.DisplayName!;
            }

            return dataset;
        }
    }
}
