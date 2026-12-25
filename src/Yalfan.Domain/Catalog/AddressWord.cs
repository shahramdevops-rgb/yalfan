using System.Globalization;
using System.Text;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// The word a group or a print has in the store's addresses, <c>handbags</c> in <c>/fa/bags?group=handbags-1</c>
/// (task 11.6c, ADR 0090): its English name in small letters, digits and hyphens. The same in every language, since a
/// Persian word becomes a string of codes when its address is copied. Only for people and search engines to read: the
/// number after it is what finds the group, so two may have one word, and a word changed breaks no address.
/// </summary>
public static class AddressWord
{
    /// <summary>The word of an English name, or null when there is none or nothing of it can stand in an address.</summary>
    public static string? From(string? englishName)
    {
        if (string.IsNullOrWhiteSpace(englishName))
        {
            return null;
        }

        var word = new StringBuilder(englishName.Length);

        // Its letters taken from their accents («Café» as cafe).
        foreach (var c in englishName.Normalize(NormalizationForm.FormKD))
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                word.Append(char.ToLowerInvariant(c));
            }
            else if (!IsInsideWord(c) && word.Length > 0 && word[^1] != '-')
            {
                word.Append('-');
            }
        }

        var trimmed = word.ToString().TrimEnd('-');
        return trimmed.Length == 0 ? null : trimmed;
    }

    /// <summary>An accent set apart from its letter, and the apostrophe of «Men's», which is read as one word.</summary>
    private static bool IsInsideWord(char c) =>
        c is '\'' or '\u2019' || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark;
}
