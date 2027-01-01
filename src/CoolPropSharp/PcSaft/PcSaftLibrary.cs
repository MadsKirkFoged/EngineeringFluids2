using System.Collections.Frozen;
using System.Collections.Immutable;
using CoolPropSharp.Data;

namespace CoolPropSharp.PcSaft;

/// <summary>All substances and pairs of substances with parameters for PC-SAFT.</summary>
/// <remarks>A library never changes: adding substances creates a new one. It can be used by several threads.</remarks>
internal sealed class PcSaftLibrary
{
    private static readonly Lazy<PcSaftLibrary> s_shipped = new(() => new PcSaftLibrary(
        PcSaftReader.ReadComponents(DataArchive.ReadText(PcSaftReader.ComponentFile), PcSaftReader.ComponentFile),
        PcSaftReader.ReadInteractions(DataArchive.ReadText(PcSaftReader.PairFile), PcSaftReader.PairFile)));

    private readonly FrozenDictionary<string, PcSaftComponent> _byName;
    private readonly FrozenDictionary<(string, string), PcSaftInteraction> _interactions;

    private PcSaftLibrary(
        ImmutableArray<PcSaftComponent> components,
        IEnumerable<KeyValuePair<(string, string), PcSaftInteraction>> interactions)
    {
        Components = components;
        _byName = IndexByName(components);
        _interactions = interactions.ToFrozenDictionary();
    }

    /// <summary>The 180 substances and 140 pairs that come with the library.</summary>
    public static PcSaftLibrary Shipped => s_shipped.Value;

    /// <summary>All substances, in the order in which they were added.</summary>
    public ImmutableArray<PcSaftComponent> Components { get; }

    /// <summary>Finds a substance by its CAS number, name or alias, as they are or in capital letters.</summary>
    /// <remarks>
    /// The original only finds a name in capital letters. Every name it finds means the same substance here.
    /// </remarks>
    /// <exception cref="UnknownFluidException">There are no parameters for this substance.</exception>
    public PcSaftComponent Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (_byName.TryGetValue(name, out PcSaftComponent? component)
            || _byName.TryGetValue(name.ToUpperInvariant(), out component))
        {
            return component;
        }

        IReadOnlyList<string> similar = NameSuggestions.FindSimilar(name, _byName.Keys);
        string hint = similar.Count > 0
            ? $"Did you mean {string.Join(" or ", similar.Select(other => $"'{other}'"))}?"
            : $"{nameof(PcSaftComponent)}.{nameof(PcSaftComponent.All)} lists all of them.";
        throw new UnknownFluidException($"PC-SAFT has no parameters for '{name}'. {hint}");
    }

    /// <summary>Finds the interaction between two different substances, given in any order.</summary>
    /// <exception cref="UnknownFluidException">
    /// It is not known. As in the original this is an error, because assuming no interaction could be very wrong.
    /// </exception>
    public PcSaftInteraction InteractionBetween(PcSaftComponent a, PcSaftComponent b) =>
        _interactions.TryGetValue(PairOf(a.CasNumber, b.CasNumber), out PcSaftInteraction? interaction)
            ? interaction
            : throw new UnknownFluidException(
                $"PC-SAFT has no interaction parameter for '{a.Name}' with '{b.Name}', so their mixture cannot be "
                + $"calculated. {nameof(PcSaftModel)}.{nameof(PcSaftModel.Create)} accepts parameters of your own.");

    /// <summary>Creates a library that also contains the substances of a JSON text.</summary>
    /// <param name="json">One substance or a list, in the format of <c>data/pcsaft/all_pcsaft_fluids.json</c>.</param>
    /// <param name="replaceExisting">Whether to replace a substance with the same CAS number, instead of failing.</param>
    /// <exception cref="InvalidFluidDataException">The text cannot be read, or a substance exists already.</exception>
    /// <remarks>One substance is added after the other, so the text cannot contain the same one twice either.</remarks>
    public PcSaftLibrary With(string json, bool replaceExisting = false) =>
        PcSaftReader.ReadComponents(json, "PC-SAFT data")
            .Aggregate(this, (library, component) => library.With(component, replaceExisting));

    private PcSaftLibrary With(PcSaftComponent added, bool replaceExisting)
    {
        HashSet<PcSaftComponent> same =
            [.. NamesOf(added).Select(name => _byName.GetValueOrDefault(name)).OfType<PcSaftComponent>()];
        if (same.Count > 0 && !replaceExisting)
        {
            throw new InvalidFluidDataException(
                $"PC-SAFT already has parameters for '{same.First()}' ({same.First().CasNumber}).");
        }

        if (same.Count > 1)
        {
            throw new InvalidFluidDataException(
                $"'{added}' ({added.CasNumber}) cannot replace several substances: {string.Join(", ", same)}.");
        }

        return new PcSaftLibrary([.. Components.Where(old => !same.Contains(old)), added], _interactions);
    }

    /// <summary>The key of a pair does not depend on the order of the two.</summary>
    internal static (string, string) PairOf(string a, string b) => string.CompareOrdinal(a, b) < 0 ? (a, b) : (b, a);

    /// <summary>If a name belongs to several substances, the last one counts, so own data win.</summary>
    private static FrozenDictionary<string, PcSaftComponent> IndexByName(IEnumerable<PcSaftComponent> components)
    {
        var index = new Dictionary<string, PcSaftComponent>(StringComparer.Ordinal);
        foreach (PcSaftComponent component in components)
        {
            foreach (string name in NamesOf(component))
            {
                index[name] = component;
            }
        }

        return index.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Everything by which a substance can be found.</summary>
    private static IEnumerable<string> NamesOf(PcSaftComponent component) => component.Aliases
        .Append(component.Name)
        .Append(component.CasNumber)
        .SelectMany(name => new[] { name, name.ToUpperInvariant() });
}
