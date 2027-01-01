using System.Collections.Immutable;
using CoolPropSharp.Data;

namespace CoolPropSharp.Cubics;

/// <summary>The fluids that can be found by name for cubic equations.</summary>
/// <remarks>
/// A library never changes: adding fluids creates a new one. It can be used from several threads at the same time.
/// </remarks>
internal sealed class CubicFluidLibrary
{
    private const string FileName = "all_cubic_fluids.json";

    private static readonly Lazy<CubicFluidLibrary> s_shipped = new(() => new CubicFluidLibrary(
        CubicFluidReader.ReadAll(DataArchive.ReadText($"cubics/{FileName}"), FileName)));

    private CubicFluidLibrary(ImmutableArray<CubicFluid> fluids) => Fluids = fluids;

    /// <summary>The 116 fluids that come with the library.</summary>
    public static CubicFluidLibrary Shipped => s_shipped.Value;

    /// <summary>All fluids; those added later follow at the end.</summary>
    public ImmutableArray<CubicFluid> Fluids { get; }

    /// <summary>Finds a fluid by its name or an alias. Upper and lower case do not matter.</summary>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    public CubicFluid Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (Search(name) is { } fluid)
        {
            return fluid;
        }

        IReadOnlyList<string> similar = NameSuggestions.FindSimilar(name, Fluids.SelectMany(NamesOf));
        string hint = similar.Count > 0
            ? $" Did you mean {string.Join(" or ", similar.Select(other => $"'{other}'"))}?"
            : "";
        throw new UnknownFluidException($"There is no fluid named '{name}' for cubic equations.{hint}");
    }

    /// <summary>Creates a library that also contains the fluids described by a JSON text.</summary>
    /// <param name="json">One fluid or a list, in the format of <c>all_cubic_fluids.json</c>.</param>
    /// <param name="replaceExisting">
    /// What to do with a fluid that has the name of an existing one: replace it when true, otherwise report an error.
    /// </param>
    /// <exception cref="InvalidFluidDataException">
    /// The text cannot be read, or a fluid exists already. No fluid is added in this case.
    /// </exception>
    public CubicFluidLibrary With(string json, bool replaceExisting = false)
    {
        ImmutableArray<CubicFluid> fluids = Fluids;
        foreach (CubicFluid added in CubicFluidReader.ReadAll(json, "cubic fluid data"))
        {
            CubicFluid? existing = fluids.FirstOrDefault(fluid => HasName(fluid, added.Name));
            fluids = (existing, replaceExisting) switch
            {
                (null, _) => fluids.Add(added),
                (_, true) => fluids.Replace(existing, added),
                _ => throw new InvalidFluidDataException(
                    $"The fluid '{added.Name}' cannot be added, because it has a name of '{existing.Name}'. Allow existing "
                    + $"fluids to be replaced if this is intended."),
            };
        }

        return new CubicFluidLibrary(fluids);
    }

    /// <summary>A fluid whose main name fits goes before one with a fitting alias.</summary>
    private CubicFluid? Search(string name) =>
        Fluids.FirstOrDefault(fluid => fluid.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? Fluids.FirstOrDefault(fluid => HasName(fluid, name));

    private static bool HasName(CubicFluid fluid, string name) =>
        NamesOf(fluid).Contains(name, StringComparer.OrdinalIgnoreCase);

    /// <summary>All names of a fluid. Many refrigerants have an empty alias in the file, which is not a name.</summary>
    private static IEnumerable<string> NamesOf(CubicFluid fluid) =>
        fluid.Aliases.Prepend(fluid.Name).Where(name => name.Length > 0);
}
