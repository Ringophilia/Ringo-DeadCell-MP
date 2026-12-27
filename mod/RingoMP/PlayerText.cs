using System.Globalization;
using System.Text;

namespace RingoMP
{
    /// Steam names also appear in the game's rich text widgets. Keep one line,
    /// strip direction overrides, and replace a missing glyph once per code point.
    internal static class PlayerText
    {
        public static string Display(string text, int limit, Func<char, bool> canDraw)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(limit, 4);
            var result = new StringBuilder(limit);
            foreach (var rune in text.EnumerateRunes())
            {
                if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format)
                {
                    continue;
                }
                if (Rune.IsWhiteSpace(rune) || Rune.IsControl(rune))
                {
                    if (result.Length > 0 && result.Length < limit && result[^1] != ' ')
                    {
                        result.Append(' ');
                    }
                    continue;
                }
                if (result.Length >= limit)
                {
                    result.Length = limit - 3;
                    return result.Append("...").ToString();
                }
                var c = rune.IsBmp ? (char)rune.Value : '?';
                result.Append(c is '<' or '>' or '&' || !canDraw(c) ? '?' : c);
            }
            return result.Length == 0 ? "?" : result.ToString().TrimEnd();
        }
    }
}
