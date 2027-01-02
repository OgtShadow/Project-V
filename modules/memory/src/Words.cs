using System.Globalization;
using System.Text;

namespace ProjectV.Modules.Memory;

/// <summary>Compares texts without capital letters, Polish marks and, roughly, inflection.</summary>
public static class Words
{
    private const int Shortest = 3; // shorter ones, such as "o" and "na", fit everything
    private const int Ending = 3; // "kawa" and "kawę", "samochód" and "samochodem"

    public static string Simplify(string text) => string.Join(' ', Split(text));

    /// <returns>How many words of the query are in the text.</returns>
    public static int Common(string query, string text)
    {
        var words = Split(text);
        return Split(query).Where(w => w.Length >= Shortest).Distinct().Count(asked => words.Any(word => Similar(asked, word)));
    }

    private static bool Similar(string one, string other)
    {
        var same = one.Zip(other).TakeWhile(p => p.First == p.Second).Count();
        return same >= Shortest && same >= Math.Max(one.Length, other.Length) - Ending;
    }

    private static string[] Split(string text)
    {
        var letters = text.ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).Select(c => char.IsLetterOrDigit(c) ? c : ' ');
        return string.Concat(letters).Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
