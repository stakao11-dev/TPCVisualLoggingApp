using System;
using System.IO;

namespace TpcVisualLogging.UnitTests.Support
{
    /// <summary>
    /// リポジトリの中のテストのデータの場所（research R15）。原本の資料はコピーせずに、その場所から読む。
    /// テストの dll の場所から上にたどり、AGENTS.md のあるフォルダをリポジトリの根とする。
    /// </summary>
    public static class RepoPaths
    {
        private static readonly Lazy<string> RootLazy = new Lazy<string>(FindRoot);

        public static string Root => RootLazy.Value;

        /// <summary>TPC-Excel V11 のサンプルデータ（servosmpl1.csv など）。</summary>
        public static string TpcExcelSamples => Path.Combine(Root, "docs", "03_reference", "tpcexcel", "source", "Tpc-Excel2024_V11", "sampl-data");

        /// <summary>TPC-Excel V11 で出した正解値（servosmpl1_servo.csv など）。</summary>
        public static string TpcExcelExpected => Path.Combine(Root, "docs", "03_reference", "tpcexcel", "source", "Tpc-Excel2024_V11", "expected");

        /// <summary>セッティング PC の TPC ロギングの CSV の見本。</summary>
        public static string TpcLoggingSamples => Path.Combine(Root, "docs", "03_reference", "rtmc64", "source", "tpc-logging");

        /// <summary>テストのプロジェクトのフォルダ（TestData、Baselines の置き場所）。</summary>
        public static string UnitTestsProject => Path.Combine(Root, "tests", "TpcVisualLogging.UnitTests");

        public static string Sample(string fileName) => Path.Combine(TpcExcelSamples, fileName);

        public static string Expected(string fileName) => Path.Combine(TpcExcelExpected, fileName);

        public static string LoggingSample(string fileName) => Path.Combine(TpcLoggingSamples, fileName);

        private static string FindRoot()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }

            throw new InvalidOperationException("リポジトリの根（AGENTS.md のあるフォルダ）が見つからない。");
        }
    }
}
