using System.Collections.Frozen;
using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.Interactions;
using CoolPropSharp.Mixtures.MultiFluid;

namespace CoolPropSharp.Mixtures.Gerg;

/// <summary>The published tables of one edition of the GERG equation. They are read from <c>data/gerg</c>.</summary>
/// <remarks>
/// They are complete: every pair of components has parameters. They are kept apart from the general data for mixtures, which
/// also contain GERG pairs, but some of them with parameters that were fitted again later.
/// </remarks>
internal sealed class GergTables
{
    /// <summary>In K. The range for which the equations were published, the same for every component.</summary>
    public const double MinimumTemperature = 60;

    /// <summary>In K.</summary>
    public const double MaximumTemperature = 700;

    /// <summary>R in J/(mol·K) for pure components and mixtures, the CODATA value of 1998.</summary>
    public const double GasConstant = 8.314472;

    private static readonly Lazy<GergTables> s_gerg2004 = new(() => new GergTables(GergEdition.Gerg2004));
    private static readonly Lazy<GergTables> s_gerg2008 = new(() => new GergTables(GergEdition.Gerg2008));
    private static readonly Lazy<GergTables> s_eosLng = new(() => new GergTables(s_gerg2008.Value));

    private readonly FrozenDictionary<string, FluidData> _componentsByName;
    private readonly FrozenDictionary<string, string> _namesByCasNumber;
    private readonly FrozenDictionary<(string, string), BinaryInteraction> _interactions;
    private readonly FrozenDictionary<string, HelmholtzEnergy> _departureFunctions;

    private GergTables(GergEdition edition)
    {
        Edition = edition;
        FluidData[] components =
            [.. Read("components").Where(BelongsToEdition).Select(GergComponentReader.Read)];
        _componentsByName = components.ToFrozenDictionary(component => component.Identity.Name);
        _namesByCasNumber = components.ToFrozenDictionary(
            component => component.Identity.CasNumber, component => component.Identity.Name);
        Names = [.. components.Select(component => component.Identity.Name)];
        _interactions = Read("interactions").Where(BelongsToEdition).ToFrozenDictionary(ComponentsOf, ReadInteraction);
        _departureFunctions = Read("departure_functions").ToFrozenDictionary(
            node => node.Text("name"), DepartureFunctionLibrary.ReadGergTerms);
    }

    /// <summary>Creates the tables of EOS-LNG, which replaces four pairs of GERG-2008.</summary>
    private GergTables(GergTables gerg2008)
    {
        Edition = GergEdition.EosLng;
        Names = gerg2008.Names;
        _componentsByName = gerg2008._componentsByName;
        _namesByCasNumber = gerg2008._namesByCasNumber;

        DataNode file = DataNode.ParseAll(DataArchive.ReadText("gerg/eos_lng.json"), "eos_lng.json").Single();
        var interactions = gerg2008._interactions.ToDictionary();
        foreach (DataNode node in file.Children("interactions"))
        {
            interactions[ComponentsOf(node)] = ReadInteraction(node);
        }

        _interactions = interactions.ToFrozenDictionary();
        _departureFunctions = gerg2008._departureFunctions.Concat(ReadDepartures(file)).ToFrozenDictionary();
    }

    public GergEdition Edition { get; }

    /// <summary>The names of the components in the order of the publication.</summary>
    public ImmutableArray<string> Names { get; }

    public static GergTables Of(GergEdition edition) => edition switch
    {
        GergEdition.Gerg2004 => s_gerg2004.Value,
        GergEdition.Gerg2008 => s_gerg2008.Value,
        GergEdition.EosLng => s_eosLng.Value,
        _ => throw new ArgumentOutOfRangeException(nameof(edition), edition, "There is no such edition."),
    };

    /// <summary>Finds a component.</summary>
    /// <param name="name">A name in <see cref="Names"/>, or any name of the same fluid in the general library.</param>
    /// <exception cref="UnknownFluidException">The fluid does not exist, or it is not a component.</exception>
    public FluidData Find(string name)
    {
        if (_componentsByName.TryGetValue(name, out FluidData? component))
        {
            return component;
        }

        if (Edition == GergEdition.Gerg2004)
        {
            // The newer edition has all components of this one, and it knows whether the name exists at all.
            string newerName = Of(GergEdition.Gerg2008).Find(name).Identity.Name;
            return _componentsByName.TryGetValue(newerName, out component)
                ? component
                : throw new UnknownFluidException($"'{name}' is a component of GERG-2008, but not of GERG-2004.");
        }

        string casNumber = FluidLibrary.Shipped.Find(name).Identity.CasNumber;
        return _namesByCasNumber.TryGetValue(casNumber, out string? gergName)
            ? _componentsByName[gergName]
            : throw new UnknownFluidException(
                $"'{name}' is not a component of the GERG equation. The components are {string.Join(", ", Names)}.");
    }

    /// <summary>The name of the component with this CAS number, or null if it is not a component.</summary>
    public string? NameOf(string casNumber) => _namesByCasNumber.GetValueOrDefault(casNumber);

    /// <summary>The interactions of some components.</summary>
    /// <param name="names">Their names as in <see cref="Names"/>.</param>
    /// <exception cref="UnknownFluidException">A component is named twice.</exception>
    public InteractionMatrix MatrixOf(ImmutableArray<string> names) => InteractionMatrix.Create(
        names.Length, (i, j) => PairOf(names[i], names[j]));

    private PairEquation PairOf(string first, string second)
    {
        if (first == second)
        {
            throw new UnknownFluidException($"{first} is in the mixture twice. Name it once, with the sum of both fractions.");
        }

        BinaryInteraction parameters = _interactions.TryGetValue((first, second), out BinaryInteraction? found)
            ? found
            : _interactions[(second, first)].Reversed();
        HelmholtzEnergy? departure = parameters.DepartureFunction is { } name
            ? new HelmholtzEnergy([_departureFunctions[name]], parameters.DepartureFactor)
            : null;
        return new PairEquation(parameters, departure);
    }

    /// <summary>Reads the list in a file. It has the name of the file.</summary>
    private static ImmutableArray<DataNode> Read(string name) =>
        DataNode.ParseAll(DataArchive.ReadText($"gerg/{name}.json"), $"{name}.json").Single().Children(name);

    private static (string, string) ComponentsOf(DataNode node) =>
        (node.Texts("components")[0], node.Texts("components")[1]);

    private static IEnumerable<KeyValuePair<string, HelmholtzEnergy>> ReadDepartures(DataNode file) =>
        file.Children("departure_functions").Select(
            node => KeyValuePair.Create(node.Text("name"), DepartureFunctionLibrary.ReadGergTerms(node)));

    private bool BelongsToEdition(DataNode node) =>
        node.Texts("models").Contains(Edition == GergEdition.Gerg2004 ? "GERG-2004" : "GERG-2008");

    private static BinaryInteraction ReadInteraction(DataNode node) => new()
    {
        TemperatureBeta = node.Number("betaT"),
        TemperatureGamma = node.Number("gammaT"),
        VolumeBeta = node.Number("betaV"),
        VolumeGamma = node.Number("gammaV"),
        DepartureFactor = node.OptionalNumber("F") ?? 0,
        DepartureFunction = node.OptionalText("departure_function"),
    };
}
