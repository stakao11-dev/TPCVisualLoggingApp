using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TpcVisualLogging.Persistence.StateFile;
using TpcVisualLogging.ViewModels.Hosting;
using TpcVisualLogging.ViewModels.Shell;

namespace TpcVisualLogging.UnitTests.Persistence
{
    /// <summary>状態のファイル（US5）のテストの共通の部品。</summary>
    internal static class StateFileTestHelper
    {
        public static readonly DateTime Now = new DateTime(2026, 12, 1, 9, 30, 0);

        public sealed class RecordingMessages : IMessageService
        {
            public List<(string Title, string Message)> Messages { get; } = new List<(string, string)>();

            public int ImportErrorCount { get; private set; }

            public void ShowImportErrors(string fileName, IReadOnlyList<string> messages, int totalCount) => ImportErrorCount++;

            public void ShowMessage(string title, string message) => Messages.Add((title, message));
        }

        /// <summary>ファイルを選ぶ画面の代わり。<see cref="Picks"/> の順に返す（空なら取り消し）。</summary>
        public sealed class FakeFileDialogs : IFileDialogService
        {
            public Queue<string?> Picks { get; } = new Queue<string?>();

            public List<(StateFileKind Kind, string Suggested)> SaveRequests { get; } = new List<(StateFileKind, string)>();

            public List<StateFileKind> OpenRequests { get; } = new List<StateFileKind>();

            public string? PickCsvToOpen() => Next();

            public string? PickStateFileToOpen(StateFileKind kind)
            {
                OpenRequests.Add(kind);
                return Next();
            }

            public string? PickStateFileToSave(StateFileKind kind, string suggestedFileName)
            {
                SaveRequests.Add((kind, suggestedFileName));
                return Next();
            }

            private string? Next() => Picks.Count == 0 ? null : Picks.Dequeue();
        }

        public sealed class FakeUnsaved : IUnsavedChangesService
        {
            public UnsavedChangesChoice Answer { get; set; } = UnsavedChangesChoice.Cancel;

            public List<UnsavedChangesViewModel> Asked { get; } = new List<UnsavedChangesViewModel>();

            public UnsavedChangesChoice Ask(UnsavedChangesViewModel changes)
            {
                Asked.Add(changes);
                return Answer;
            }
        }

        public static MainViewModel CreateMain(
            RecordingMessages? messages = null,
            FakeFileDialogs? dialogs = null,
            FakeUnsaved? unsaved = null,
            AlwaysYes? confirm = null) =>
            new MainViewModel(
                AnalysisModuleRegistry.Discover(typeof(MainViewModel).Assembly),
                dialogs ?? new FakeFileDialogs(),
                messages ?? new RecordingMessages(),
                clock: () => Now,
                confirm: confirm ?? new AlwaysYes(),
                unsaved: unsaved ?? new FakeUnsaved());

        /// <summary>はい／いいえの確かめ（いつも「はい」）。</summary>
        public sealed class AlwaysYes : IConfirmService
        {
            public bool Confirm(string title, string message) => true;
        }

        public static string Sample(string file) => Support.RepoPaths.Sample(file);

        public static string Logging(string file) => Support.RepoPaths.LoggingSample(file);

        /// <summary>解析を選んでタブを作り、CSV を読み込む。</summary>
        public static async Task<AnalysisTabViewModel> OpenTab(MainViewModel main, string moduleId, string path)
        {
            var tab = main.OpenAnalysis(moduleId);
            Assert.That(await main.OpenCsvAsync(path), Is.True, path);
            return tab;
        }

        /// <summary>テストごとの一時フォルダ（終わったら消す）。</summary>
        public static string NewTempFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "TpcVisualLoggingTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return folder;
        }

        /// <summary>ZIP の中身を読み、書き換えて、同じ場所に書き直す（壊れたファイルや新しい版のファイルを作るため）。</summary>
        public static void RewriteZip(string path, Action<Dictionary<string, byte[]>> edit)
        {
            var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            using (var zip = ZipFile.OpenRead(path))
            {
                foreach (var e in zip.Entries)
                {
                    using var s = e.Open();
                    using var ms = new MemoryStream();
                    s.CopyTo(ms);
                    entries[e.FullName] = ms.ToArray();
                }
            }

            edit(entries);
            File.Delete(path);
            using var outZip = ZipFile.Open(path, ZipArchiveMode.Create);
            foreach (var kv in entries)
            {
                using var s = outZip.CreateEntry(kv.Key).Open();
                s.Write(kv.Value, 0, kv.Value.Length);
            }
        }

        public static string Utf8(byte[] bytes) => new System.Text.UTF8Encoding(false).GetString(bytes);

        public static byte[] Utf8(string text) => new System.Text.UTF8Encoding(false).GetBytes(text);

        /// <summary>ZIP の中の 1 つのファイルの名前（data/ の CSV など）。</summary>
        public static string EntryName(string path, Func<string, bool> match)
        {
            using var zip = ZipFile.OpenRead(path);
            return zip.Entries.Select(e => e.FullName).First(match);
        }
    }
}
