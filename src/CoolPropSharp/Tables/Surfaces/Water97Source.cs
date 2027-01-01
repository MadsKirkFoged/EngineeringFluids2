using System.Collections.Immutable;
using CoolPropSharp.Numerics;
using CoolPropSharp.Water97;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Takes the tables from the industrial formulation of water.</summary>
/// <remarks>
/// The formulation consists of several equations, and the properties have small kinks where two of them meet. For
/// enthalpy and entropy the regions of the tables therefore follow those of the formulation.
/// </remarks>
internal sealed class Water97Source(Water97Model model)
    : SurfaceSource(model, new ModelSaturation(model))
{
    /// <summary>The regions end so far below and above the critical pressure. These are multiples of it.</summary>
    private const double EndOfSubcritical = 0.999;
    private const double StartOfSupercritical = 1.001;

    /// <summary>In Pa. Lower pressures are close to the end of the formulation.</summary>
    private const double LowestPressureOfHotGas = 700;

    /// <summary>
    /// How far the temperature may differ from that of the published backward equations, in K. They are accurate to
    /// 0.025 K.
    /// </summary>
    private const double SearchRadius = 0.5;

    /// <summary>
    /// In K. The equation of the hot gas holds above, but not at the upper limit of the others, so this is the next
    /// number.
    /// </summary>
    private static readonly double s_lowestTemperatureOfHotGas = Math.BitIncrement(WaterConstants.MaximumTemperature);

    /// <inheritdoc/>
    public override string Name => "IF97";

    /// <inheritdoc/>
    public override string Range => InvariantText.Of(
        $"{base.Range}, and for a gas above {WaterConstants.MaximumTemperature} K up to "
        + $"{WaterConstants.MaximumTemperatureOfHotGas} K and {WaterConstants.MaximumPressureOfHotGas} Pa");

    /// <inheritdoc/>
    public override ImmutableArray<Region> RegionsFor(SurfaceKind kind, double lowestPressure)
    {
        if (kind == SurfaceKind.TemperatureDensity)
        {
            throw new UnsupportedInputException(
                "The industrial formulation of water cannot calculate states from temperature and density, so there "
                + "are no such tables. Use tables made from \"HEOS\".");
        }

        AxisScale supercritical = AxisScale.Logarithmic(StartOfSupercritical * CriticalPressure, HighestPressure);
        AxisScale hotGas = AxisScale.Logarithmic(LowestPressureOfHotGas, WaterConstants.MaximumPressureOfHotGas);

        var borders = new PressureBorders(this, kind);
        BorderCurve coldest = borders.Coldest(supercritical, LowestTemperature);
        BorderCurve hottestSupercritical = borders.Isotherm(supercritical, HighestTemperature);
        ImmutableArray<Region> supercriticalRegions = kind == SurfaceKind.PressureTemperature
            ? [new Region("supercritical", supercritical, coldest, hottestSupercritical)]
            : SplitSupercritical(borders, supercritical, coldest, hottestSupercritical);

        return
        [
            .. RegionsOfBothPhases(borders, lowestPressure, EndOfSubcritical * CriticalPressure),
            .. supercriticalRegions,
            new Region(
                "hot gas", hotGas,
                borders.Isotherm(hotGas, s_lowestTemperatureOfHotGas),
                borders.Isotherm(hotGas, WaterConstants.MaximumTemperatureOfHotGas)),
        ];
    }

    private static ImmutableArray<Region> SplitSupercritical(
        PressureBorders borders, AxisScale range, BorderCurve coldest, BorderCurve hottest)
    {
        BorderCurve startOfDense = borders.Isotherm(range, WaterConstants.MinimumTemperatureOfNearCritical);
        BorderCurve endOfDense = borders.Along(range, RegionBoundaries.TemperatureBetween2And3);
        return
        [
            new Region("compressed liquid", range, coldest, startOfDense),
            new Region("dense fluid", range, startOfDense, endOfDense),
            new Region("supercritical gas", range, endOfDense, hottest),
        ];
    }

    /// <inheritdoc/>
    public override bool IsInGapAtCriticalPressure(double pressure) =>
        pressure >= EndOfSubcritical * CriticalPressure && pressure <= StartOfSupercritical * CriticalPressure;

    /// <inheritdoc/>
    /// <remarks>
    /// The published equations for the temperature do not exactly fit to those for the enthalpy and entropy. The
    /// temperature is therefore improved until enthalpy or entropy are exactly the given ones.
    /// </remarks>
    public override FluidState StateAt(SurfaceKind kind, double primary, double secondary)
    {
        if (kind.Secondary == Property.Temperature)
        {
            return base.StateAt(kind, primary, secondary);
        }

        double pressure = primary;
        FluidState approximate;
        try
        {
            approximate = base.StateAt(kind, primary, secondary);
        }
        catch (OutOfRangeException) when (pressure <= WaterConstants.MaximumPressureOfHotGas)
        {
            return StateBetween(
                    s_lowestTemperatureOfHotGas, WaterConstants.MaximumTemperatureOfHotGas, phase: null)
                ?? throw new OutOfRangeException(
                    $"The industrial formulation of water has no state with {kind.Secondary} = {secondary} at "
                    + $"{pressure} Pa.");
        }

        return approximate.Phase == Phase.TwoPhase
            ? approximate
            : StateBetween(
                Math.Max(approximate.Temperature - SearchRadius, WaterConstants.MinimumTemperature),
                Math.Min(approximate.Temperature + SearchRadius, WaterConstants.MaximumTemperature),
                approximate.Phase) ?? approximate;

        // Returns null when the state is not between these temperatures, or when the density cannot be found at one of
        // them. The latter happens within 0.1 K of the critical point.
        FluidState? StateBetween(double lowest, double highest, Phase? phase)
        {
            FluidState At(double temperature) =>
                Model.StateAt(Property.Pressure, pressure, Property.Temperature, temperature, phase);

            try
            {
                RootResult temperature = BracketedRoot.Toms748(t => At(t)[kind.Secondary] - secondary, lowest, highest);
                return temperature.Found ? At(temperature.Root) : null;
            }
            catch (SolutionNotFoundException)
            {
                return null;
            }
        }
    }
}
