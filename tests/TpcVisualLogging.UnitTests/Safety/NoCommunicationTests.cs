using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NUnit.Framework;
using TpcVisualLogging.UnitTests.Support;

namespace TpcVisualLogging.UnitTests.Safety
{
    /// <summary>
    /// spec 001 の部品がコントローラと通信しないこと（T040。FR-049、constitution 原則 I）。
    /// 自前のアセンブリが、通信ライブラリや取得の部品を参照せず、ネイティブの関数の呼び出し（DllImport）も持たないことを確かめる。
    /// </summary>
    [TestFixture]
    public class NoCommunicationTests
    {
        private static IEnumerable<string> OwnAssemblies()
        {
            string testDir = AppDomain.CurrentDomain.BaseDirectory;
            foreach (var f in Directory.EnumerateFiles(testDir, "TpcVisualLogging.*.dll"))
            {
                if (!Path.GetFileName(f).StartsWith("TpcVisualLogging.UnitTests", StringComparison.OrdinalIgnoreCase))
                {
                    yield return f;
                }
            }

            // App（exe）は、テストと同じ構成の出力を見る
            string config = new DirectoryInfo(testDir).Parent!.Name; // bin/<構成>/net48
            string appExe = config.Equals("E2E", StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(RepoPaths.Root, "artifacts", "e2e", "TPCVisualLoggingApp.exe")
                : Path.Combine(RepoPaths.Root, "src", "TpcVisualLogging.App", "bin", config, "net48", "TPCVisualLoggingApp.exe");
            if (File.Exists(appExe))
            {
                yield return appExe;
            }
        }

        [Test]
        public void OwnAssemblies_AreFound()
        {
            var names = OwnAssemblies().Select(Path.GetFileName).ToList();

            Assert.That(names, Does.Contain("TpcVisualLogging.Data.dll"));
            Assert.That(names, Does.Contain("TpcVisualLogging.Analysis.dll"));
            Assert.That(names, Does.Contain("TpcVisualLogging.ViewModels.dll"));
        }

        [TestCaseSource(nameof(OwnAssemblies))]
        public void Assembly_HasNoCommunication(string path)
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            var md = pe.GetMetadataReader();

            var references = md.AssemblyReferences.Select(h => md.GetString(md.GetAssemblyReference(h).Name)).ToList();
            Assert.That(references.Where(r => r.IndexOf("Acquisition", StringComparison.OrdinalIgnoreCase) >= 0), Is.Empty,
                "取得の部品を参照していない");

            // ネイティブの DLL の名前は ModuleRef の表にある（DllImport があれば行ができる）
            var moduleRefs = Enumerable.Range(1, md.GetTableRowCount(System.Reflection.Metadata.Ecma335.TableIndex.ModuleRef))
                .Select(i => md.GetString(md.GetModuleReference(System.Reflection.Metadata.Ecma335.MetadataTokens.ModuleReferenceHandle(i)).Name))
                .ToList();
            Assert.That(moduleRefs, Is.Empty, "ネイティブの関数の呼び出し（DllImport）を持たない: " + string.Join(", ", moduleRefs));
        }
    }
}
