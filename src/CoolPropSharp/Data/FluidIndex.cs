using System.Collections.Immutable;

namespace CoolPropSharp.Data;

/// <summary>
/// The files <c>index.tsv</c> in the folders with fluid files. They repeat the names from the fluid files, so that a fluid can be
/// found without reading all of them.
/// </summary>
/// <remarks>
/// Each line describes one fluid: file name, name, CAS number and aliases, separated by tabs. Lines that start with
/// '#' are comments. A unit test compares the index with the fluid files and writes a corrected index when they
/// differ. The folder <c>fluids</c> contains the files of CoolProp, <c>added-fluids</c> those of further fluids.
/// </remarks>
internal static class FluidIndex
{
    private const char Separator = '\t';

    private const string Header =
        """
        # Names of the fluids in this folder. Generated from the JSON files; not part of the original CoolProp.
        # Columns, separated by tabs: file name, name, CAS number, aliases.

        """;

    /// <summary>The folders with fluid files.</summary>
    public static ImmutableArray<string> Folders { get; } = ["fluids", "added-fluids"];

    /// <summary>
    /// The fluids of all folders in the order of the original's fluid list: alphabetical, ignoring case.
    /// </summary>
    public static ImmutableArray<FluidIndexEntry> Read() =>
    [
        .. Folders.SelectMany(ReadFolder).OrderBy(entry => entry.FileName, StringComparer.OrdinalIgnoreCase),
    ];

    /// <summary>Reads the text of the index of one folder.</summary>
    public static string ReadText(string folder) => DataArchive.ReadText($"{folder}/index.tsv").ReplaceLineEndings("\n");

    private static IEnumerable<FluidIndexEntry> ReadFolder(string folder) =>
        ReadText(folder).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(line => !line.StartsWith('#'))
            .Select(line => ParseLine(folder, line));

    /// <summary>Creates the text of the index file.</summary>
    public static string Format(IEnumerable<FluidIndexEntry> entries) =>
        Header + string.Concat(entries
            .OrderBy(entry => entry.FileName, StringComparer.OrdinalIgnoreCase)
            .Select(FormatLine));

    private static string FormatLine(FluidIndexEntry entry) =>
        string.Join(Separator, [entry.FileName, entry.Name, entry.CasNumber, .. entry.Aliases]) + "\n";

    private static FluidIndexEntry ParseLine(string folder, string line) =>
        line.Split(Separator) is [string fileName, string name, string casNumber, .. string[] aliases]
            ? new FluidIndexEntry(folder, fileName, name, casNumber, [.. aliases])
            : throw new InvalidDataException($"{folder}/index.tsv has a line with fewer than three columns: '{line}'.");
}

/// <summary>One line of the fluid index.</summary>
/// <param name="Folder">Folder of the JSON file in the <see cref="DataArchive"/>.</param>
/// <param name="FileName">Name of the JSON file without folder and extension.</param>
/// <param name="Name">Canonical name of the fluid.</param>
/// <param name="CasNumber">CAS registry number.</param>
/// <param name="Aliases">Other names.</param>
internal sealed record FluidIndexEntry(
    string Folder, string FileName, string Name, string CasNumber, ImmutableArray<string> Aliases)
{
    /// <summary>Path of the JSON file in the <see cref="DataArchive"/>.</summary>
    public string Path => $"{Folder}/{FileName}.json";
}
