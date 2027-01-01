using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.Residual;

namespace CoolPropSharp.Mixtures.Interactions;

/// <summary>
/// The functions alphar_ij by which some pairs of components depart from the simple mixing rules. Several similar pairs
/// can share one.
/// </summary>
/// <remarks>A library never changes. Adding functions creates a new one.</remarks>
internal sealed class DepartureFunctionLibrary
{
    private static readonly Lazy<DepartureFunctionLibrary> s_shipped = new(ReadShipped);

    private readonly ImmutableDictionary<string, HelmholtzEnergy> _functions;

    private DepartureFunctionLibrary(ImmutableDictionary<string, HelmholtzEnergy> functions) => _functions = functions;

    /// <summary>The functions that come with the library.</summary>
    public static DepartureFunctionLibrary Shipped => s_shipped.Value;

    /// <summary>A library without functions.</summary>
    public static DepartureFunctionLibrary Empty { get; } = new(
        ImmutableDictionary.Create<string, HelmholtzEnergy>(StringComparer.Ordinal));

    /// <summary>The names under which functions can be found, including their other names.</summary>
    public IEnumerable<string> Names => _functions.Keys;

    /// <summary>Returns the function with a name.</summary>
    /// <exception cref="ArgumentException">There is no such function.</exception>
    public HelmholtzEnergy Find(string name) => _functions.TryGetValue(name, out HelmholtzEnergy? function)
        ? function
        : throw new ArgumentException($"There is no departure function named '{name}'.", nameof(name));

    /// <summary>Creates a library that also contains the functions described by a JSON text.</summary>
    /// <param name="json">In the format of <c>data/mixtures/mixture_departure_functions.json</c>.</param>
    /// <param name="replaceExisting">
    /// What to do with a name that exists already: replace the function when true, otherwise report an error.
    /// </param>
    /// <exception cref="InvalidFluidDataException">
    /// The text cannot be read, or a function exists already. Nothing is added in this case.
    /// </exception>
    public DepartureFunctionLibrary With(string json, bool replaceExisting = false)
    {
        ImmutableDictionary<string, HelmholtzEnergy> functions = _functions;
        foreach (DataNode node in DataNode.ParseAll(json, "departure functions"))
        {
            string[] names = [node.Text("Name"), .. node.Has("aliases") ? node.Texts("aliases") : []];
            HelmholtzEnergy function = Read(node);
            foreach (string name in names.Distinct())
            {
                if (functions.ContainsKey(name) && !replaceExisting)
                {
                    throw node.Error(
                        $"there is a departure function named '{name}' already. Allow existing ones to be replaced if this "
                        + $"is intended");
                }

                functions = functions.SetItem(name, function);
            }
        }

        return new DepartureFunctionLibrary(functions);
    }

    /// <summary>
    /// Reads terms of the kind that GERG-2008 uses. The simple ones have eta = beta = 0, which makes their exponential
    /// factor 1.
    /// </summary>
    public static HelmholtzEnergy ReadGergTerms(DataNode node) =>
        new([new GergGaussianTerm(ReadBellShapedRows(node))]);

    /// <summary>Functions that CoolProp does not have are in a file of their own.</summary>
    private static DepartureFunctionLibrary ReadShipped() => Empty
        .With(DataArchive.ReadText("mixtures/mixture_departure_functions.json"))
        .With(DataArchive.ReadText("mixtures/added_departure_functions.json"));

    private static HelmholtzEnergy Read(DataNode node) => node.Text("type") switch
    {
        "Exponential" => new HelmholtzEnergy([new ExponentialTerm(ReadExponentialRows(node))]),
        "GERG-2008" => ReadGergTerms(node),
        "Gaussian+Exponential" => ReadGaussianAndExponential(node),
        var type => throw node.Error($"the type '{type}' of a departure function is not known"),
    };

    /// <summary>
    /// The first Npower rows are simple or exponential terms, the others are Gaussian bells in temperature and density.
    /// </summary>
    private static HelmholtzEnergy ReadGaussianAndExponential(DataNode node)
    {
        ImmutableArray<ExponentialCoefficients> exponential = ReadExponentialRows(node);
        ImmutableArray<GaussianCoefficients> gaussian = ReadBellShapedRows(node);
        double count = node.Number("Npower");
        if (count < 0 || count > gaussian.Length)
        {
            throw node.Error($"\"Npower\" is {count}, but there are {gaussian.Length} terms");
        }

        return new HelmholtzEnergy([
            new ExponentialTerm(exponential[..(int)count]),
            new GaussianTerm(gaussian[(int)count..])]);
    }

    private static ImmutableArray<ExponentialCoefficients> ReadExponentialRows(DataNode node) => node.Rows(
        row => ExponentialCoefficients.WithDensityDecay(row["n"], row["d"], row["t"], row["l"]), "n", "d", "t", "l");

    private static ImmutableArray<GaussianCoefficients> ReadBellShapedRows(DataNode node) => node.Rows(
        row => new GaussianCoefficients(
            row["n"], row["d"], row["t"], row["eta"], row["epsilon"], row["beta"], row["gamma"]),
        "n", "d", "t", "eta", "epsilon", "beta", "gamma");
}
