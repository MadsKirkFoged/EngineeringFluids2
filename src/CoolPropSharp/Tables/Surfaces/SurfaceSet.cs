using System.Collections.Immutable;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// The surfaces of one fluid. Each is read from a file or calculated when it is needed for the first time.
/// </summary>
internal sealed class SurfaceSet
{
    private readonly ImmutableDictionary<SurfaceKind, Lazy<Surface>> _surfaces;

    /// <param name="source">The model that the tables are calculated from.</param>
    /// <param name="options">How they are made.</param>
    /// <param name="store">Where they are kept, or null to keep them in memory only.</param>
    /// <param name="builder">Calculates them.</param>
    public SurfaceSet(SurfaceSource source, SurfaceOptions options, SurfaceStore? store, SurfaceBuilder builder)
    {
        Surface Provide(SurfaceKind kind)
        {
            var plan = SurfacePlan.Create(source, kind, options);
            return store is null ? builder.Build(plan) : store.GetOrBuild(plan, builder);
        }

        _surfaces = SurfaceKind.All.ToImmutableDictionary(kind => kind, kind => new Lazy<Surface>(() => Provide(kind)));
    }

    /// <summary>Returns a surface. The first call for each kind can take many seconds.</summary>
    /// <exception cref="UnsupportedInputException">The source has no surface of this kind.</exception>
    public Surface this[SurfaceKind kind] => _surfaces[kind].Value;

    /// <summary>Calculates all surfaces that the source can have.</summary>
    public void Complete()
    {
        foreach (SurfaceKind kind in SurfaceKind.All)
        {
            try
            {
                _ = this[kind];
            }
            catch (UnsupportedInputException)
            {
                // The industrial formulation of water has no states for temperature and density.
            }
        }
    }
}
