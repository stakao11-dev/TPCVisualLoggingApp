using System.Globalization;
using TpcVisualLogging.Analysis.Common;
using TpcVisualLogging.Localization;

namespace TpcVisualLogging.ViewModels
{
    /// <summary>
    /// 画面に出す文字を Localization から作る（FR-045）。
    /// 画面の数値は CurrentCulture、ファイルに書く数値は InvariantCulture（FR-048。ファイルの部品で扱う）。
    /// </summary>
    public static class Text
    {
        public static string Get(string key) =>
            Strings.ResourceManager.GetString(key, CultureInfo.CurrentUICulture) ?? key;

        public static string Format(string key, params object[] args) =>
            string.Format(CultureInfo.CurrentCulture, Get(key), args);

        /// <summary>入力欄の文字を数値にする。読めなければ NaN（検査で「数値を入れてください」になる）。</summary>
        public static double ParseNumber(string? text) =>
            double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out var v) ? v : double.NaN;

        /// <summary>入力欄の文字を整数にする。読めなければ null。</summary>
        public static int? ParseInt(string? text) =>
            int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out var v) ? v : (int?)null;

        /// <summary>入力欄に出す数値（値を失わない書き方）。</summary>
        public static string FormatNumber(double value) => value.ToString("R", CultureInfo.CurrentCulture);

        public static string ErrorMessage(SettingsError error) =>
            Format("Error_" + error.Code, Get("Field_" + error.Field));

        public static string ParityText(ParityNote note)
        {
            switch (note.Kind)
            {
                case ParityNoteKind.ExceedsTpcExcelPointLimit:
                    return Get("Parity_ExceedsPointLimit");
                case ParityNoteKind.NonIntegerControlCycle:
                    return Get("Parity_NonIntegerCycle");
                case ParityNoteKind.OnAxisPointAngle:
                    return Format("Parity_OnAxisPoint", note.PointNumbers.Count);
                default:
                    return note.Kind.ToString();
            }
        }
    }
}
