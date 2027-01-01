using System.Collections.Concurrent;

namespace CoolPropSharp.Api;

/// <summary>
/// Remembers the models of recent fluid strings, so that repeated calls with the same fluid stay fast.
/// </summary>
/// <remarks>
/// A cache belongs to one factory, so to one configuration and one set of fluids. Models never change, so they can be
/// shared between threads.
/// </remarks>
internal sealed class ModelCache(ModelFactory factory)
{
    /// <summary>
    /// Keeps the memory bounded when a program varies the composition and so uses ever new fluid strings.
    /// </summary>
    private const int MaximumCount = 200;

    private readonly ConcurrentDictionary<string, FluidModel> _models = new(StringComparer.Ordinal);

    /// <summary>
    /// The models with the usual settings and the fluids that come with the library. Nothing that a program changes has an
    /// influence on them.
    /// </summary>
    public static ModelCache Default { get; } = new(new ModelFactory(Configuration.Default));

    /// <summary>Creates the models.</summary>
    public ModelFactory Factory { get; } = factory;

    private Configuration Configuration => Factory.Configuration;

    /// <summary>
    /// Returns the model of a fluid string for one call that calculates something, and creates it on the first call.
    /// </summary>
    /// <exception cref="UnsupportedModelException">The backend does not exist or is too slow to start.</exception>
    public FluidModel Get(string fluid)
    {
        ArgumentNullException.ThrowIfNull(fluid);
        if (_models.TryGetValue(fluid, out FluidModel? known))
        {
            return known;
        }

        FluidSpecification specification = FluidStringParser.Parse(fluid, Configuration.FractionDecimalSeparator);
        if (IsSlowToStart(specification))
        {
            throw new UnsupportedModelException(
                $"'{fluid}' first calculates tables, which is too slow for a one-line call. "
                + $"Create the model once with {nameof(CoolProp)}.{nameof(CoolProp.LoadModel)} and pass it instead.");
        }

        FluidModel model = Factory.Create(specification);

        if (_models.Count >= MaximumCount)
        {
            _models.Clear();
        }

        return _models.GetOrAdd(fluid, model);
    }

    /// <summary>
    /// Returns the model of a fluid string for a caller that keeps the model or asks about the fluid itself. So those that
    /// <see cref="Get"/> refuses are also allowed. A model with tables is always a new one: its tables take much memory, and the file
    /// with its options may have changed.
    /// </summary>
    /// <exception cref="UnsupportedModelException">The backend does not exist.</exception>
    public FluidModel GetEvenWithTables(string fluid)
    {
        ArgumentNullException.ThrowIfNull(fluid);
        FluidSpecification specification = FluidStringParser.Parse(fluid, Configuration.FractionDecimalSeparator);
        return specification.Backend.IsTabular() ? Factory.Create(specification) : Get(fluid);
    }

    /// <summary>
    /// Calculating tables can take minutes. CoolProp therefore refuses them where they could start unnoticed.
    /// </summary>
    private bool IsSlowToStart(FluidSpecification fluid) =>
        fluid.Backend.IsTabular()
        && !(fluid.Backend == Backend.SurfaceTable && Configuration.AllowSurfacesInPropsSI);
}
