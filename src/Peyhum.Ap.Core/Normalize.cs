using System.Globalization;
using System.Text;

namespace Peyhum.Ap.Core;

/// <summary>Helpers that make names and reference numbers comparable.</summary>
public static class Normalize
{
    private static readonly string[] CompanySuffixes =
        ["inc", "incorporated", "ltd", "limited", "ltee", "ltée", "corp", "corporation", "co", "llc", "lp", "ulc", "the"];

    /// <summary>"INV-00123" and "inv 123" both become "INV123".</summary>
    public static string Reference(string value)
    {
        var sb = new StringBuilder();
        foreach (var c in value.ToUpperInvariant())
        {
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        }

        // Drop leading zeros in each run of digits so INV-00123 matches INV-123.
        var s = sb.ToString();
        var result = new StringBuilder();
        for (var i = 0; i < s.Length; i++)
        {
            var startOfNumber = char.IsDigit(s[i]) && (i == 0 || !char.IsDigit(s[i - 1]));
            if (startOfNumber)
            {
                var j = i;
                while (j < s.Length - 1 && s[j] == '0' && char.IsDigit(s[j + 1])) j++;
                i = j;
            }

            result.Append(s[i]);
        }

        return result.ToString();
    }

    /// <summary>"Maple Leaf Foods Inc." becomes "maple leaf foods"; accents are removed.</summary>
    public static string CompanyName(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }

        var words = sb.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !CompanySuffixes.Contains(w));
        return string.Join(' ', words);
    }

    /// <summary>Removes spaces and dashes from a tax number: "12345 6789 RT0001" becomes "123456789RT0001".</summary>
    public static string TaxNumber(string value) =>
        new(value.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
}
