using System.Collections.Immutable;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// The model that tables are calculated from: its range, its saturation curve and the regions in which it is smooth.
/// </summary>
internal abstract class SurfaceSource
{
    /// <summary>In K. Models are not reliable at the very end of their range.</summary>
    private const double MarginBelowHighestTemperature = 0.5;

    /// <summary>
    /// The borders change so steeply next to the critical point that the pressures below it get regions of their own,
    /// whose nodes crowd at the upper end. They start at this multiple of the critical pressure.
    /// </summary>
    private const double StartOfNearCritical = 0.9;

    /// <summary>Jumps of a saturation curve lie above this multiple of the critical pressure or temperature.</summary>
    private const double StartOfJumps = 0.995;

    /// <summary>The same as the margin of the temperature, but as a factor.</summary>
    private const double HighestPressureFactor = 0.99;

    /// <summary>In kg/m³.</summary>
    private readonly double _criticalDensity;

    protected SurfaceSource(FluidModel model, ISaturation saturation)
    {
        Model = model;
        Saturation = saturation;
        CriticalTemperature = model.Constant(Property.CriticalTemperature);
        CriticalPressure = model.Constant(Property.CriticalPressure);
        _criticalDensity = model.Constant(Property.CriticalMassDensity);
        TripleTemperature = model.Constant(Property.TriplePointTemperature);
        LowestTemperature = Math.Max(TripleTemperature, model.Constant(Property.MinimumTemperature));
        LowestPressure = model.Constant(Property.TriplePointPressure);
        HighestTemperature = model.Constant(Property.MaximumTemperature) - MarginBelowHighestTemperature;
        HighestPressure = HighestPressureFactor * model.Constant(Property.MaximumPressure);
    }

    /// <summary>Short name of the kind of model, for file names.</summary>
    public abstract string Name { get; }

    public FluidModel Model { get; }

    /// <summary>Liquid and vapour in equilibrium.</summary>
    public ISaturation Saturation { get; }

    /// <summary>In K.</summary>
    public double CriticalTemperature { get; }

    /// <summary>In Pa.</summary>
    public double CriticalPressure { get; }

    /// <summary>In K.</summary>
    public double TripleTemperature { get; }

    /// <summary>
    /// In Pa. Up to this pressure liquid and vapour are distinguished. That is the critical pressure, but the curves of
    /// some blends end a little below.
    /// </summary>
    public virtual double HighestBoilingPressure => CriticalPressure;

    /// <summary>
    /// Whether density, enthalpy and entropy jump on the saturation curve close to the critical point.
    /// </summary>
    protected virtual bool HasJumpsOnSaturationCurve => false;

    /// <summary>Lowest temperature of the tables in K.</summary>
    public double LowestTemperature { get; }

    /// <summary>Highest temperature of the tables in K. Those of IF97 have another region for hotter gas.</summary>
    public double HighestTemperature { get; }

    /// <summary>Lowest pressure of the tables in Pa: that of the triple point.</summary>
    public double LowestPressure { get; }

    /// <summary>Highest pressure of the tables in Pa.</summary>
    public double HighestPressure { get; }

    /// <summary>The range of the tables, for error messages.</summary>
    public virtual string Range =>
        InvariantText.Of($"{LowestTemperature} K to {HighestTemperature} K and up to {HighestPressure} Pa");

    /// <summary>Divides the range into regions without a jump or a kink inside.</summary>
    /// <param name="kind">The coordinates of the regions.</param>
    /// <param name="lowestPressure">
    /// Where the regions start, in Pa. Those for temperature and density ignore it.
    /// </param>
    /// <exception cref="UnsupportedInputException">There are no tables of this kind.</exception>
    public abstract ImmutableArray<Region> RegionsFor(SurfaceKind kind, double lowestPressure);

    /// <summary>
    /// Whether the saturation curve can be the border of a region. If it jumps, then so do all positions in the region,
    /// and a table cannot follow.
    /// </summary>
    /// <param name="range">The pressures or temperatures of the region.</param>
    /// <param name="critical">The critical pressure or temperature.</param>
    public bool IsSaturationSmoothOn(AxisScale range, double critical) =>
        !HasJumpsOnSaturationCurve || range.Upper < StartOfJumps * critical;

    /// <summary>The regions of liquid and vapour below the critical pressure.</summary>
    /// <param name="borders">Makes the borders.</param>
    /// <param name="lowestPressure">Where the regions start, in Pa.</param>
    /// <param name="highestPressure">Where they end, in Pa. It must be close to the critical pressure.</param>
    protected IEnumerable<Region> RegionsOfBothPhases(
        PressureBorders borders, double lowestPressure, double highestPressure)
    {
        IEnumerable<Region> LiquidAndVapour(string suffix, AxisScale range) =>
        [
            new("liquid" + suffix, range,
                borders.Coldest(range, LowestTemperature), borders.SaturatedLiquid(range), Phase.Gas),
            new("vapour" + suffix, range,
                borders.SaturatedVapour(range), borders.Isotherm(range, HighestTemperature), Phase.Liquid),
        ];

        // Tables that start at a very high pressure have only the regions next to the critical pressure.
        double startOfNear = StartOfNearCritical * CriticalPressure;
        IEnumerable<Region> usual = lowestPressure < startOfNear
            ? LiquidAndVapour("", AxisScale.Logarithmic(lowestPressure, startOfNear))
            : [];
        return
        [
            .. usual,
            .. LiquidAndVapour(
                " near the critical pressure", AxisScale.DenseAtUpperEnd(startOfNear, highestPressure)),
        ];
    }

    /// <summary>
    /// Whether a pressure is so close to the critical one that it lies between the regions below and above it. Nothing is smooth
    /// there, so no table contains it.
    /// </summary>
    public abstract bool IsInGapAtCriticalPressure(double pressure);

    /// <summary>Calculates a state with the model.</summary>
    /// <param name="kind">Says which two properties are given.</param>
    /// <param name="primary">Value of the first one.</param>
    /// <param name="secondary">Value of the second one.</param>
    /// <inheritdoc cref="FluidModel.StateAt" path="/exception"/>
    public virtual FluidState StateAt(SurfaceKind kind, double primary, double secondary) =>
        Model.StateAt(kind.Primary, primary, kind.Secondary, secondary);

    /// <summary>Whether <see cref="EstimateAt"/> knows more than <see cref="StateAt"/>.</summary>
    public virtual bool HasEstimates => false;

    /// <summary>
    /// Calculates a state whose viscosity and conductivity are estimates. They are less exact than those of
    /// <see cref="StateAt"/>, but exist for all dilute gases.
    /// </summary>
    /// <inheritdoc cref="StateAt"/>
    public virtual FluidState EstimateAt(SurfaceKind kind, double primary, double secondary) =>
        StateAt(kind, primary, secondary);

    /// <summary>
    /// Whether the model knows the viscosity or the conductivity in the whole range. A table cannot tell where it does not.
    /// </summary>
    /// <param name="property">One of these two. The model has an equation for it.</param>
    public virtual bool IsKnownEverywhere(Property property) => true;

    /// <summary>Returns the name of the phase of a uniform fluid.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="density">In kg/m³.</param>
    public Phase PhaseOf(double temperature, double pressure, double density) =>
        new CriticalValues(CriticalTemperature, CriticalPressure, _criticalDensity).PhaseOf(temperature, pressure, density);

    /// <summary>Returns the source for a model.</summary>
    /// <exception cref="UnsupportedModelException">There are no tables for this kind of model.</exception>
    public static SurfaceSource Of(FluidModel model) => model switch
    {
        PureFluidModel pure => new HelmholtzSource(pure),
        Water97Model water => new Water97Source(water),
        _ => throw new UnsupportedModelException(
            $"Tables of this kind can be made from the Helmholtz energy equation of a pure fluid or from the "
            + $"industrial formulation of water, but not from a {model.GetType().Name}."),
    };
}
