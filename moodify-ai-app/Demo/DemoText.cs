using System.Globalization;
using System.Text;

namespace moodify_ai_app.Demo
{
    internal static class DemoText
    {
        /// <summary>Lower case, without accents or punctuation: "Işık, Çalışma!" becomes "isik calisma".</summary>
        public static string Normalize(string text)
        {
            var result = new StringBuilder();
            foreach (char c in (text ?? "").Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                char lower = char.ToLowerInvariant(c);
                if (lower == 'ı') lower = 'i';
                else if (lower == 'ø') lower = 'o';

                if (char.IsLetterOrDigit(lower)) result.Append(lower);
                else if (result.Length > 0 && result[result.Length - 1] != ' ') result.Append(' ');
            }
            return result.ToString().Trim();
        }
    }
}
