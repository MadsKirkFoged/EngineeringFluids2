using CoolPropSharp.Tables.Grids;

namespace CoolPropSharp;

/// <summary>A pure fluid whose properties are interpolated in tables that another model has filled.</summary>
/// <remarks>
/// <para>
/// They exist because CoolProp has them, and are not a way to save time: the equations of a pure fluid are more accurate and mostly
/// faster. Where time matters, take a <see cref="SurfaceModel"/>. With the usual grid, the typical relative error of a density is
/// 1e-8 to 1e-7 for <see cref="TableInterpolation.Bicubic"/> and 1e-6 for the other method. Close to the critical point it is much
/// larger, up to some ten percent.
/// </para>
/// <code>
/// GridTableModel water = GridTableModel.Create(Fluid.LoadPure("Water"), TableInterpolation.Bicubic);
/// GridTableState steam = water.StateAt(Property.Pressure, 1e6, Property.MassEnthalpy, 3e6);
/// </code>
/// <para>
/// The tables do not know exactly where the fluid freezes. Up to one step of the grid beyond the melting curve, they give the
/// values of a liquid.
/// </para>
/// <para>
/// The tables are calculated when the first state needs them, which can take some seconds. So create the model once and keep it.
/// In a folder they are kept between two runs of a program.
/// </para>
/// <para>
/// A state can be calculated from the pressure and temperature, density, enthalpy, entropy, internal energy or vapour quality,
/// or from the temperature and density, entropy or vapour quality.
/// </para>
/// <para>
/// <see cref="SurfaceModel"/> is the other kind of table. It is used in the same way.
/// </para>
/// </remarks>
public sealed class GridTableModel : FluidModel
{
    private readonly GridTables _tables;
    private readonly GridStateFinder _finder;

    private GridTableModel(
        FluidModel source, TableInterpolation interpolation, GridTableOptions options, GridTables tables)
    {
        Source = source;
        Options = options;
        Interpolation = interpolation;
        _tables = tables;
        _finder = new GridStateFinder(tables, interpolation);
    }

    /// <summary>The model that calculates the tables.</summary>
    public FluidModel Source { get; }

    /// <summary>The size of the tables.</summary>
    public GridTableOptions Options { get; }

    /// <summary>How values between the points of the tables are calculated.</summary>
    public TableInterpolation Interpolation { get; }

    /// <inheritdoc/>
    public override string Name => Source.Name;

    /// <inheritdoc/>
    public override double MolarMass => Source.MolarMass;

    /// <inheritdoc/>
    public override FluidDescription Description => Source.Description;

    internal GridTables Tables => _tables;

    /// <summary>Creates a model that interpolates.</summary>
    /// <param name="source">The equations for the tables: a <see cref="PureFluidModel"/>, or a <see cref="CubicModel"/> of one
    /// fluid.</param>
    /// <param name="interpolation">The method.</param>
    /// <param name="options">The size of the tables, or null for the usual one.</param>
    /// <param name="folder">
    /// A folder in which the tables are kept for the next time, or null to keep them in memory only. It is created if it does
    /// not exist. Tables that do not fit to the fluid, the settings or the version of the library are calculated again. If a file
    /// cannot be written later, the tables stay in memory and nothing else changes.
    /// </param>
    /// <exception cref="UnsupportedModelException">Tables of this kind of model are not possible.</exception>
    /// <exception cref="InvalidTableOptionsException">
    /// The grid is too small or too large, or the folder cannot be used.
    /// </exception>
    public static GridTableModel Create(
        FluidModel source, TableInterpolation interpolation, GridTableOptions? options = null, string? folder = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        options ??= GridTableOptions.Default;
        options.Validate();
        ThrowIfImpossible(source);
        GridStore? store = folder is null ? null : new GridStore(folder, source);
        return new GridTableModel(source, interpolation, options, new GridTables(source, options, store));
    }

    /// <summary>Returns a model with the same tables and another method.</summary>
    public GridTableModel With(TableInterpolation interpolation) => new(Source, interpolation, Options, _tables);

    /// <summary>Calculates all tables now, so that no later call has to wait for them.</summary>
    /// <returns>This model.</returns>
    public GridTableModel Prepare()
    {
        _ = (_tables.Saturation, _tables.OfEnthalpy, _tables.OfTemperature);
        return this;
    }

    /// <inheritdoc/>
    public override double Constant(Property property) => Source.Constant(property);

    /// <inheritdoc/>
    /// <remarks>
    /// <para>
    /// An imposed liquid or gas may lie a little beyond the saturation curve. How far depends on the grid, because the values
    /// come from the nearest cell on this side of the curve.
    /// </para>
    /// <para>
    /// If the fluid has two phases, the state is a <see cref="SaturatedTableState"/>, which can do more than its base class: it
    /// has the saturated liquid and vapour, derivatives in the two-phase region and a splined density.
    /// </para>
    /// <code>
    /// if (water.StateAt(Property.Pressure, 1e6, Property.MassQuality, 0.1) is SaturatedTableState boiling)
    /// {
    ///     double viscosityOfLiquid = boiling.Liquid.Viscosity;
    /// }
    /// </code>
    /// </remarks>
    public override GridTableState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null)
    {
        (KnownProperty a, KnownProperty b) = KnownProperty.Sort(
            PureFluids.MolarInput.Create(first, firstValue, MolarMass),
            PureFluids.MolarInput.Create(second, secondValue, MolarMass));
        return _finder.Solve(a, b, imposedPhase) switch
        {
            UniformCondition uniform => new UniformTableState(this, uniform),
            SaturatedCondition saturated => new SaturatedTableState(this, saturated),
            _ => throw new InvalidOperationException("There is no other condition."),
        };
    }

    /// <remarks>
    /// The original refuses a mixture only in some of its calculations. Between bubble and dew point it returns states that are
    /// not in equilibrium: see 09-T5 in docs/DIFFERENCES.md.
    /// </remarks>
    private static void ThrowIfImpossible(FluidModel source)
    {
        bool isPossible = source is PureFluidModel or CubicModel { IsPure: true };
        if (!isPossible)
        {
            throw new UnsupportedModelException(
                $"There are no BICUBIC or TTSE tables of '{source.Name}' with a {source.GetType().Name}. They are available for "
                + $"one fluid with Helmholtz energy equations (HEOS) or a cubic equation (SRK, PR).");
        }
    }
}
