using CoolPropSharp.Tables.Surfaces;

namespace CoolPropSharp;

/// <summary>
/// A pure fluid whose properties are interpolated in tables, which are made from another model. Its fluid string is
/// "SVDSBTL&amp;HEOS::" or "SVDSBTL&amp;IF97::" with the name of the fluid.
/// </summary>
/// <remarks>
/// <para>
/// The range of the fluid is divided into regions with exact borders, such as the saturation curve. In each region the
/// values at many nodes are decomposed into a few products of curves, and the curves are interpolated. This library calls
/// such a table a surface. The original calls the method SVDSBTL, after the singular value decomposition and the spline-based
/// table lookup of IAPWS G13-15, and this name remains in fluid strings.
/// </para>
/// <para>
/// With the default grid the error of the density is typically below 0.001 %. It is larger within a thousandth of the
/// width of a region from its border, where there are no nodes: for a vapour just above the boiling temperature about
/// 0.1 %, and up to 4 % close to the critical pressure.
/// </para>
/// <para>
/// A state can be created from pressure and temperature, enthalpy or entropy, from temperature and density, and from
/// the vapour quality and pressure or temperature. Besides these properties there are the internal energy, the speed of
/// sound, and the viscosity and conductivity if the model behind the tables has them. Heat capacities and derivatives
/// are not available.
/// </para>
/// <para>
/// With the usual options, calculating the tables takes some seconds to half a minute. Each table is made when a state needs it for the first
/// time and then stays in the memory as long as the model does, so keep the model.
/// </para>
/// <para>
/// <see cref="GridTableModel"/> is the other kind of table. It is used in the same way.
/// </para>
/// </remarks>
public sealed class SurfaceModel : FluidModel
{
    private readonly SurfaceSource _source;
    private readonly SurfaceStateFinder _states;

    internal SurfaceModel(FluidModel source, SurfaceOptions options, SurfaceStore? store, SurfaceBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(source);
        options.Validate();
        _source = SurfaceSource.Of(source);
        ThrowIfOtherSubstance(options.CriticalPatch.Source, source);
        if (options.MinimumPressure < _source.LowestPressure)
        {
            throw new OutOfRangeException(
                $"The tables of {source.Name} cannot start at {options.MinimumPressure} Pa, because it does not boil "
                + $"below the pressure of the triple point, {_source.LowestPressure} Pa.");
        }

        Options = options;
        Surfaces = new SurfaceSet(_source, options, store, builder);
        Patch = new Lazy<CriticalPatch?>(CreatePatch);
        _states = new SurfaceStateFinder(_source, Surfaces, Patch);
    }

    /// <summary>Makes tables from a model.</summary>
    /// <param name="source">
    /// A <see cref="PureFluidModel"/> or a <see cref="Water97Model"/>. The latter has no states for temperature and
    /// density.
    /// </param>
    /// <param name="options">How the tables are made, or null for the default.</param>
    /// <param name="folder">
    /// A folder in which the tables are kept for the next time, or null to keep them in memory only. It is created if it does
    /// not exist. Files that do not fit are replaced. If a file cannot be written later, the tables stay in memory and nothing
    /// else changes.
    /// </param>
    /// <exception cref="InvalidTableOptionsException">The options are wrong, or the folder cannot be used.</exception>
    /// <exception cref="OutOfRangeException">The lowest pressure is below that of the triple point.</exception>
    /// <exception cref="UnsupportedModelException">Tables cannot be made from this kind of model.</exception>
    public static SurfaceModel Create(FluidModel source, SurfaceOptions? options = null, string? folder = null) =>
        new(source, options ?? SurfaceOptions.Default, folder is null ? null : new SurfaceStore(folder), new());

    /// <inheritdoc/>
    public override string Name => Source.Name;

    /// <inheritdoc/>
    public override double MolarMass => Source.MolarMass;

    /// <inheritdoc/>
    public override FluidDescription Description => Source.Description;

    /// <summary>The model that the tables are made from.</summary>
    public FluidModel Source => _source.Model;

    /// <summary>How the tables are made.</summary>
    public SurfaceOptions Options { get; }

    /// <summary>The tables.</summary>
    internal SurfaceSet Surfaces { get; }

    /// <summary>The box around the critical point, or null when there is none.</summary>
    internal Lazy<CriticalPatch?> Patch { get; }

    /// <summary>Calculates all tables now, so that no later call has to wait for them.</summary>
    /// <returns>This model.</returns>
    public SurfaceModel Prepare()
    {
        Surfaces.Complete();
        _ = Patch.Value;
        return this;
    }

    /// <inheritdoc/>
    public override double Constant(Property property) => Source.Constant(property);

    /// <inheritdoc/>
    /// <remarks>A phase cannot be imposed, because the tables contain only stable states.</remarks>
    public override SurfaceState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null)
    {
        if (imposedPhase is not null)
        {
            throw new UnsupportedInputException("Tables contain only stable states, so no phase can be imposed.");
        }

        (KnownProperty a, KnownProperty b) = KnownProperty.Sort(
            PerKilogram(first, firstValue), PerKilogram(second, secondValue));
        ISurfaceProperties properties = (a.Property, b.Property) switch
        {
            (Property.Temperature or Property.Pressure, Property.MassQuality) =>
                _states.FindBoiling(a.Property, a.Value, b.Value),
            _ when SurfaceKind.Find(a.Property, b.Property) is { } kind => kind.Primary == a.Property
                ? _states.Find(kind, a.Value, b.Value)
                : _states.Find(kind, b.Value, a.Value),
            _ => throw new UnsupportedInputException(
                $"There are no tables for {first} and {second}. They exist for pressure with temperature, enthalpy or "
                + $"entropy, for temperature with density, and for the vapour quality with pressure or temperature."),
        };
        return new SurfaceState(this, properties);
    }

    private KnownProperty PerKilogram(Property property, double value)
    {
        // Liquid and vapour of a pure substance have the same molar mass, so both qualities are the same.
        (Property mass, double factor) = property == Property.MolarQuality
            ? (Property.MassQuality, 1)
            : MolarBasis.OfMolar(property, MolarMass);
        return KnownProperty.Finite(property, value) with { Property = mass, Value = value * factor };
    }

    /// <summary>
    /// The states in the box can come from another equation, but not from another fluid. The molar masses show it well enough, and
    /// two equations of the same fluid have nearly the same one.
    /// </summary>
    private static void ThrowIfOtherSubstance(FluidModel? patch, FluidModel source)
    {
        const double SameMass = 1e-3;
        SurfaceOptions.Require(
            patch is null || Math.Abs(patch.MolarMass / source.MolarMass - 1) < SameMass,
            $"The tables of {source.Name} cannot take the states next to the critical point from {patch?.Name}, which is "
            + $"another fluid.");
    }

    private CriticalPatch? CreatePatch()
    {
        CriticalPatchOptions options = Options.CriticalPatch;
        if (options.Mode == CriticalPatchMode.Off)
        {
            return null;
        }

        SurfaceSource source = options.Source is { } model ? SurfaceSource.Of(model) : _source;
        CriticalPatchBox box = options.Box ?? (options.Mode == CriticalPatchMode.Fixed
            ? CriticalPatchBox.Default
            : PatchCalibration.FindBox(source, Surfaces[SurfaceKind.PressureTemperature]));
        return new CriticalPatch(source, box);
    }
}
