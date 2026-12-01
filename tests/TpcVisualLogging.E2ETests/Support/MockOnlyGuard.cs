using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;

namespace TpcVisualLogging.E2ETests.Support
{
    /// <summary>
    /// モック専用の exe を起動する前の確認（T038。constitution 原則 I、ADR-005、research R12）。
    /// 1 つでも満たさなければ起動しない。exe を起動せずに、ファイルの情報だけで確かめる。
    /// </summary>
    public static class MockOnlyGuard
    {
        public const string FlavorKey = "TpcVisualLogging.BuildFlavor";
        public const string FlavorValue = "MockOnly";

        /// <summary>exe のフォルダにあってはならないファイル（通信ライブラリの DLL。sdk.md）。</summary>
        private static readonly string[] ForbiddenFiles = { "Rt64eccomnt64.dll", "Rt64eccomnt.dll" };

        /// <summary>本物の取得部品のアセンブリの名前の形（spec 002 で決める名前。それまでは *.Acquisition.*.dll）。</summary>
        private const string ForbiddenAssemblyPattern = "*.Acquisition.*.dll";

        /// <summary>確かめる。満たさないことがあれば、その理由の一覧を返す（空なら起動してよい）。</summary>
        public static IReadOnlyList<string> Check(string exePath)
        {
            var problems = new List<string>();
            if (!File.Exists(exePath))
            {
                problems.Add("exe がない: " + exePath);
                return problems;
            }

            string dir = Path.GetDirectoryName(Path.GetFullPath(exePath))!;
            foreach (var name in ForbiddenFiles)
            {
                if (Directory.EnumerateFiles(dir, name, SearchOption.AllDirectories).Any())
                {
                    problems.Add("通信ライブラリの DLL がある: " + name);
                }
            }

            foreach (var file in Directory.EnumerateFiles(dir, ForbiddenAssemblyPattern, SearchOption.AllDirectories))
            {
                problems.Add("本物の取得部品のアセンブリがある: " + Path.GetFileName(file));
            }

            string? flavor = ReadAssemblyMetadata(exePath, FlavorKey);
            if (flavor != FlavorValue)
            {
                problems.Add($"モック専用の構成でビルドされていない（{FlavorKey} = {flavor ?? "なし"}）");
            }

            return problems;
        }

        /// <summary>アセンブリの AssemblyMetadataAttribute の値を、読み込まずに（実行せずに）読む。</summary>
        public static string? ReadAssemblyMetadata(string assemblyPath, string key)
        {
            using var stream = File.OpenRead(assemblyPath);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata)
            {
                return null;
            }

            var md = pe.GetMetadataReader();
            foreach (var handle in md.GetAssemblyDefinition().GetCustomAttributes())
            {
                var attr = md.GetCustomAttribute(handle);
                if (GetAttributeTypeName(md, attr) != "System.Reflection.AssemblyMetadataAttribute")
                {
                    continue;
                }

                // 値の並び: 0x0001（prolog）、キー（SerString）、値（SerString）
                var blob = md.GetBlobReader(attr.Value);
                if (blob.ReadUInt16() != 1)
                {
                    continue;
                }

                string? k = blob.ReadSerializedString();
                string? v = blob.ReadSerializedString();
                if (k == key)
                {
                    return v;
                }
            }

            return null;
        }

        private static string GetAttributeTypeName(MetadataReader md, CustomAttribute attr)
        {
            EntityHandle typeHandle;
            if (attr.Constructor.Kind == HandleKind.MemberReference)
            {
                typeHandle = md.GetMemberReference((MemberReferenceHandle)attr.Constructor).Parent;
            }
            else if (attr.Constructor.Kind == HandleKind.MethodDefinition)
            {
                typeHandle = md.GetMethodDefinition((MethodDefinitionHandle)attr.Constructor).GetDeclaringType();
            }
            else
            {
                return string.Empty;
            }

            if (typeHandle.Kind == HandleKind.TypeReference)
            {
                var tr = md.GetTypeReference((TypeReferenceHandle)typeHandle);
                return md.GetString(tr.Namespace) + "." + md.GetString(tr.Name);
            }

            if (typeHandle.Kind == HandleKind.TypeDefinition)
            {
                var td = md.GetTypeDefinition((TypeDefinitionHandle)typeHandle);
                return md.GetString(td.Namespace) + "." + md.GetString(td.Name);
            }

            return string.Empty;
        }
    }
}
