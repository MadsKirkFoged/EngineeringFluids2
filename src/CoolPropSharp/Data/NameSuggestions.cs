namespace CoolPropSharp.Data;

/// <summary>Finds names that resemble a misspelt one, for use in error messages.</summary>
internal static class NameSuggestions
{
    private const int MaximumCount = 3;

    /// <summary>Shorter texts occur by chance inside too many names.</summary>
    private const int ShortestMeaningfulPart = 4;

    /// <summary>Returns the most similar names, best first. The list is empty when nothing is similar.</summary>
    public static IReadOnlyList<string> FindSimilar(string text, IEnumerable<string> names)
    {
        // Names that differ only in case are one suggestion; the one that sorts last has the most small letters.
        string[] differentNames =
            [.. names.GroupBy(name => name, StringComparer.OrdinalIgnoreCase).Select(group => group.Max(StringComparer.Ordinal)!)];

        // "R1234ze" is an incomplete name of R1234ze(E) and R1234ze(Z), so the user has to choose.
        string[] isomers =
        [
            .. differentNames.Where(name => name.StartsWith($"{text}(", StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.Ordinal),
        ];
        if (isomers.Length > 1)
        {
            return isomers;
        }

        var candidates = differentNames
            .Select(name => (Name: name, Distance: Distance(text, name)))
            .Where(candidate => candidate.Distance <= LargestAcceptedDistance(text))
            .OrderBy(candidate => candidate.Distance)
            .ThenBy(candidate => candidate.Name, StringComparer.Ordinal)
            .ToList();

        // If only the case was wrong, anything else would be noise.
        int count = candidates is [{ Distance: 0 }, ..] ? 1 : MaximumCount;
        return [.. candidates.Take(count).Select(candidate => candidate.Name)];
    }

    /// <summary>One typing mistake in every three letters.</summary>
    private static int LargestAcceptedDistance(string text) => Math.Max(1, text.Length / 3);

    private static int Distance(string text, string name)
    {
        bool isPartOfName = text.Length >= ShortestMeaningfulPart
                            && name.Contains(text, StringComparison.OrdinalIgnoreCase);
        return isPartOfName && name.Length > text.Length
            ? 1
            : EditDistance(text.ToUpperInvariant(), name.ToUpperInvariant());
    }

    /// <summary>
    /// The Levenshtein distance: the smallest number of letters to insert, delete or replace to turn one text into
    /// the other.
    /// </summary>
    private static int EditDistance(string a, string b)
    {
        // previous[j] is the distance between the first i letters of a and the first j letters of b.
        int[] previous = [.. Enumerable.Range(0, b.Length + 1)];
        for (int i = 0; i < a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i + 1;
            for (int j = 0; j < b.Length; j++)
            {
                int replace = previous[j] + (a[i] == b[j] ? 0 : 1);
                int insertOrDelete = Math.Min(previous[j + 1], current[j]) + 1;
                current[j + 1] = Math.Min(replace, insertOrDelete);
            }

            previous = current;
        }

        return previous[b.Length];
    }
}
