using System.Collections.Frozen;
using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Mixtures.Interactions;

/// <summary>A well-known mixture, for example a refrigerant blend or a typical natural gas.</summary>
/// <param name="Name">For example "R410A".</param>
/// <param name="Fluids">The names of its components.</param>
/// <param name="Composition">Their mole fractions.</param>
internal sealed record PredefinedMixture(string Name, ImmutableArray<string> Fluids, Composition Composition)
{
    /// <summary>Every name in a fluid string ends like this, or with the same in capitals.</summary>
    public const string Ending = ".mix";

    /// <summary>The name in a fluid string, for example "R410A.mix".</summary>
    public string FullName => Name + Ending;
}

/// <summary>
/// The list of well-known mixtures. In a fluid string they have the ending ".mix", as in "R410A.mix". Without it, "R410A"
/// is the blend that is treated like a pure fluid and has an equation of its own.
/// </summary>
internal static class PredefinedMixtures
{
    private static readonly Lazy<FrozenDictionary<string, PredefinedMixture>> s_mixtures = new(Read);

    /// <summary>All mixtures in alphabetical order.</summary>
    public static IEnumerable<PredefinedMixture> All =>
        s_mixtures.Value.Values.Distinct().OrderBy(mixture => mixture.Name, StringComparer.Ordinal);

    /// <summary>Returns a mixture, or null when there is no such mixture.</summary>
    /// <param name="name">As in the list, or entirely in capitals: "R410A.mix" or "R410A.MIX".</param>
    /// <remarks>The ending is compared first, so that the list is not read for the name of a pure fluid.</remarks>
    public static PredefinedMixture? Find(string name) =>
        name.EndsWith(PredefinedMixture.Ending, StringComparison.OrdinalIgnoreCase)
            ? s_mixtures.Value.GetValueOrDefault(name)
            : null;

    private static FrozenDictionary<string, PredefinedMixture> Read()
    {
        var mixtures = new Dictionary<string, PredefinedMixture>(StringComparer.Ordinal);
        foreach (DataNode node in ReadOriginal().Concat(ReadAdditions()))
        {
            var mixture = new PredefinedMixture(
                node.Text("name"),
                node.Texts("fluids"),
                new Composition(node.Numbers("mole_fractions").AsSpan()));
            mixtures[mixture.FullName] = mixture;
            mixtures[mixture.FullName.ToUpperInvariant()] = mixture;
        }

        return mixtures.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static ImmutableArray<DataNode> ReadOriginal()
    {
        const string File = "predefined_mixtures.json";
        return DataNode.ParseAll(DataArchive.ReadText($"mixtures/{File}"), File);
    }

    /// <summary>Blends with a designation of ASHRAE that CoolProp does not have.</summary>
    private static ImmutableArray<DataNode> ReadAdditions()
    {
        const string File = "added_predefined_mixtures.json";
        return DataNode.ParseAll(DataArchive.ReadText($"mixtures/{File}"), File).Single().Children("mixtures");
    }
}
