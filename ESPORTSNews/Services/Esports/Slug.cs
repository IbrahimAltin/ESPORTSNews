using System.Globalization;
using System.Text;

namespace ESPORTSNews.Services.Esports
{
    public static class Slug
    {
        /// <summary>"Eternal Fire" → "eternal-fire", "Beşiktaş" → "besiktas".</summary>
        public static string From(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "unknown";
            var lower = text.Trim()
                .Replace('ı', 'i').Replace('İ', 'i')
                .ToLowerInvariant();
            var normalized = lower.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(normalized.Length);
            var lastDash = false;
            foreach (var c in normalized)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
                {
                    sb.Append(c);
                    lastDash = false;
                }
                else if (!lastDash && sb.Length > 0)
                {
                    sb.Append('-');
                    lastDash = true;
                }
            }
            var result = sb.ToString().Trim('-');
            return result.Length == 0 ? "unknown" : (result.Length > 120 ? result[..120] : result);
        }
    }
}
