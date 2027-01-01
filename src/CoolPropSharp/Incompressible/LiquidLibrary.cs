using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Incompressible;

/// <summary>The incompressible liquids that can be found by name.</summary>
/// <remarks>
/// A file is read when its liquid is asked for the first time, and only once. A library never changes: adding liquids
/// creates a new one. It can be used from several threads at the same time.
/// </remarks>
internal sealed class LiquidLibrary
{
    private const string Folder = "incompressible";

    /// <summary>Alphabetical order ignores upper and lower case, but "MEG" and "meg" are different names.</summary>
    private static readonly Comparer<string> s_alphabetical = Comparer<string>.Create((a, b) =>
        StringComparer.OrdinalIgnoreCase.Compare(a, b) is var order and not 0 ? order : string.CompareOrdinal(a, b));

    private static readonly Lazy<LiquidLibrary> s_shipped = new(() => new LiquidLibrary(
        DataArchive.ListFiles(Folder).ToImmutableSortedDictionary(
            path => Path.GetFileNameWithoutExtension(path),
            path => new Lazy<IncompressibleLiquid>(() => ReadFile(path)),
            s_alphabetical)));

    private readonly ImmutableSortedDictionary<string, Lazy<IncompressibleLiquid>> _liquids;

    private LiquidLibrary(ImmutableSortedDictionary<string, Lazy<IncompressibleLiquid>> liquids) => _liquids = liquids;

    /// <summary>The 127 liquids that come with the library.</summary>
    public static LiquidLibrary Shipped => s_shipped.Value;

    /// <summary>All names in alphabetical order.</summary>
    public IEnumerable<string> Names => _liquids.Keys;

    /// <summary>All liquids in alphabetical order. The first call reads all files.</summary>
    public IEnumerable<IncompressibleLiquid> All => _liquids.Values.Select(liquid => liquid.Value);

    /// <summary>Tells whether there is a liquid with this name. Upper and lower case matter.</summary>
    public bool Contains(string name) => _liquids.ContainsKey(name);

    /// <summary>Finds a liquid by its name. Upper and lower case matter.</summary>
    /// <exception cref="UnknownFluidException">There is no such liquid.</exception>
    public IncompressibleLiquid Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (_liquids.TryGetValue(name, out Lazy<IncompressibleLiquid>? liquid))
        {
            return liquid.Value;
        }

        IncompressibleLiquid[] similar = FindSimilar(name);
        string hint = similar.Length > 0
            ? $"Did you mean {string.Join(" or ", similar.Select(other => $"'{other.Name}' ({other.Description})"))}?"
            : $"{nameof(IncompressibleLiquid)}.{nameof(IncompressibleLiquid.All)} lists all of them.";
        throw new UnknownFluidException($"There is no incompressible liquid named '{name}'. {hint}");
    }

    /// <summary>
    /// Finds liquids that may be meant, by their descriptions or else by similar names. Most names are abbreviations,
    /// so "Ethylene Glycol" leads to "MEG".
    /// </summary>
    private IncompressibleLiquid[] FindSimilar(string name)
    {
        const int ShortestWord = 4;
        const int MaximumCount = 3;
        string word = OnlyLettersAndDigits(name);
        IncompressibleLiquid[] described = word.Length < ShortestWord
            ? []
            : [.. All
                .Where(liquid => OnlyLettersAndDigits(liquid.Description)
                    .Contains(word, StringComparison.OrdinalIgnoreCase))
                .OrderBy(liquid => liquid.Description.Length)
                .Take(MaximumCount)];
        return described.Length > 0
            ? described
            : [.. NameSuggestions.FindSimilar(name, Names).Select(similar => _liquids[similar].Value)];
    }

    private static string OnlyLettersAndDigits(string text) => string.Concat(text.Where(char.IsLetterOrDigit));

    /// <summary>Creates a library that also contains the liquids of a JSON text.</summary>
    /// <param name="json">One liquid or a list, in the format of the files in <c>data/incompressible</c>.</param>
    /// <remarks>A liquid with the name of an existing one replaces it.</remarks>
    /// <exception cref="InvalidFluidDataException">
    /// The text cannot be read, or it would turn a pure liquid into a solution or the other way round.
    /// </exception>
    public LiquidLibrary With(string json)
    {
        var liquids = _liquids;
        foreach (IncompressibleLiquid added in Read(json))
        {
            if (liquids.TryGetValue(added.Name, out var existing) && existing.Value.IsSolution != added.IsSolution)
            {
                throw new InvalidFluidDataException(
                    $"The liquid '{added.Name}' exists already. A pure liquid cannot be replaced by a solution, or the "
                    + $"other way round.");
            }

            liquids = liquids.Remove(added.Name).Add(added.Name, new Lazy<IncompressibleLiquid>(added));
        }

        return new LiquidLibrary(liquids);
    }

    /// <summary>Reads liquids without adding them to a library.</summary>
    /// <exception cref="InvalidFluidDataException">The text cannot be read.</exception>
    public static ImmutableArray<IncompressibleLiquid> Read(string json) =>
        [.. DataNode.ParseAll(json, "liquid data").Select(file => new IncompressibleLiquid(LiquidReader.Read(file)))];

    private static IncompressibleLiquid ReadFile(string path) => new(
        LiquidReader.Read(DataNode.ParseAll(DataArchive.ReadText(path), Path.GetFileName(path)).Single()));
}
