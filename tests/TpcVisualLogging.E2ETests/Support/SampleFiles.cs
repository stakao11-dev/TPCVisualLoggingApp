using System;
using System.IO;

namespace TpcVisualLogging.E2ETests.Support
{
    /// <summary>
    /// E2E で開くサンプルの CSV。原本（docs/03_reference/*/source/ の製品のサンプル）を直接開かず、
    /// 呼ぶたびに新しい一時フォルダへコピーして、そのパスを返す。アプリが CSV の隣に状態のファイルなどを保存しても、
    /// 原本のフォルダは汚れず、テストどうしも影響し合わない。
    /// 一時フォルダは %TEMP%\TpcVisualLoggingE2E\ の下に作る（scripts/e2e.ps1 が終わったあとにまとめて消す）。
    /// </summary>
    public static class SampleFiles
    {
        /// <summary>TPC-Excel のサンプル（tpcexcel/source/Tpc-Excel2024_V11/sampl-data）をコピーして、コピーのパスを返す。</summary>
        /// <param name="file">ファイル名（例: cirsmpl2.csv）。</param>
        public static string Copy(string file) =>
            CopyToTemp(Path.Combine(AppSession.RepoRoot, "docs", "03_reference", "tpcexcel", "source", "Tpc-Excel2024_V11", "sampl-data", file));

        /// <summary>ロギングのサンプル（rtmc64/source/tpc-logging）をコピーして、コピーのパスを返す。</summary>
        /// <param name="file">ファイル名（例: tpc_9ch_sample(en).csv）。</param>
        public static string CopyLogging(string file) =>
            CopyToTemp(Path.Combine(AppSession.RepoRoot, "docs", "03_reference", "rtmc64", "source", "tpc-logging", file));

        private static string CopyToTemp(string source)
        {
            if (!File.Exists(source))
            {
                throw new FileNotFoundException("サンプルがない: " + source, source);
            }

            string folder = Path.Combine(Path.GetTempPath(), "TpcVisualLoggingE2E", "samples", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string copy = Path.Combine(folder, Path.GetFileName(source));
            File.Copy(source, copy);

            // 原本が読み取り専用でも、コピーは書けるようにする
            File.SetAttributes(copy, FileAttributes.Normal);
            return copy;
        }
    }
}
