using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Cubics;

/// <summary>
/// A pure fluid with a cubic equation: its limits, its saturation curve, and the questions that all state calculations ask.
/// </summary>
internal sealed class PureCubic
{
    /// <summary>
    /// Largest error of a property in a result, as a fraction of its typical size. A search that ends at a jump exceeds it.
    /// </summary>
    private const double LargestError = 1e-8;

    /// <summary>
    /// Error of a property, as a fraction of its typical size, that comes from rounding. Close to the critical point the
    /// density of a saturated phase has only about 12 digits.
    /// </summary>
    private const double Rounding = 1e-12;

    private readonly CubicAtComposition _cubic;

    /// <param name="equation">The equation for one component.</param>
    public PureCubic(CubicMixtureEquation equation)
    {
        _cubic = equation.At(new Composition(1));
        SaturationTables tables = SaturationTables.Of(equation.Form);
        CubicComponent fluid = equation.Fluids[0];
        double criticalTemperature = fluid.Fluid.CriticalTemperature;
        double lowest = CubicSaturation.LowestTemperature(_cubic, tables, criticalTemperature);
        Limits = new FluidLimits
        {
            CriticalTemperature = criticalTemperature,
            CriticalPressure = fluid.Fluid.CriticalPressure,
            CriticalDensity = fluid.CriticalDensity,
            HighestSaturationTemperature = criticalTemperature,
            HighestSaturationPressure = fluid.Fluid.CriticalPressure,
            TripleTemperature = lowest,
            TriplePressure = CubicSaturation.PressureAt(_cubic, tables, lowest),
            MaximumTemperature = _cubic.Limits.MaximumTemperature,
            MaximumPressure = _cubic.Limits.MaximumPressure,
        };
        Saturation = new CubicSaturation(_cubic, tables, Limits);

        double coldest = Math.Min(lowest, _cubic.Limits.MinimumTemperature);
        LowestTemperature = Equation.EndOfPositiveHeatCapacity(criticalTemperature, coldest);
        HighestTemperature = Equation.EndOfPositiveHeatCapacity(criticalTemperature, Limits.SearchTemperature);
    }

    public EquationOfState Equation => _cubic.Equation;

    /// <summary>
    /// The critical point and the range. The equation has no triple point; the saturation curve starts at the end of its
    /// tables.
    /// </summary>
    public FluidLimits Limits { get; }

    public CubicSaturation Saturation { get; }

    /// <summary>In K. No search goes below it.</summary>
    public double LowestTemperature { get; }

    /// <summary>In K. No search goes above it.</summary>
    public double HighestTemperature { get; }

    /// <summary>In mol/m³. Every state has a lower density.</summary>
    public double DensityOfClosePacking => _cubic.DensityOfClosePacking;

    public ImmutableArray<double> DensitiesAt(double temperature, double pressure) =>
        _cubic.DensitiesAt(temperature, pressure);

    /// <inheritdoc cref="CubicAtComposition.DensityWithInternalEnergy"/>
    public double? DensityWithInternalEnergy(double temperature, double energy) =>
        _cubic.DensityWithInternalEnergy(temperature, energy);

    /// <summary>
    /// Returns the density in mol/m³ of the stable phase. If a liquid and a gas are possible, the vapour pressure decides, or
    /// below the saturation curve the lower fugacity.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa. Must be positive.</param>
    public double StableDensity(double temperature, double pressure)
    {
        ImmutableArray<double> densities = DensitiesAt(temperature, pressure);
        (double gas, double liquid) = (densities[0], densities[^1]);
        if (gas == liquid)
        {
            return gas;
        }

        bool isGas = Saturation.Covers(temperature)
            ? pressure < Saturation.PressureAt(temperature)
            : Equation.At(temperature, gas).Fugacity < Equation.At(temperature, liquid).Fugacity;
        return isGas ? gas : liquid;
    }

    /// <summary>A state of a single phase.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="imposedPhase">The phase if it is known.</param>
    public FlashResult SinglePhase(double temperature, double density, Phase? imposedPhase = null)
    {
        double pressure = Equation.PressureAt(temperature, density).Pressure;
        return new FlashResult(
            temperature, pressure, density, imposedPhase ?? Limits.PhaseOf(temperature, pressure, density));
    }

    /// <summary>
    /// Returns a state of a single phase that was found without asking whether it is stable. Liquid and vapour that would form
    /// instead cannot be calculated below the saturation curve.
    /// </summary>
    /// <exception cref="OutOfRangeException">The fluid would split into liquid and vapour.</exception>
    public FlashResult RequireStable(FlashResult state)
    {
        const double SameDensity = 1e-6;
        return state.Pressure > 0
            && Math.Abs(StableDensity(state.Temperature, state.Pressure) / state.Density - 1) <= SameDensity
            ? state
            : throw new OutOfRangeException(
                $"At {state.Temperature} K and {state.Density} mol/m³, the fluid consists of liquid and vapour. They cannot be "
                + $"calculated, because the saturation curve starts at {Limits.TripleTemperature} K.");
    }

    /// <summary>The value of a molar property in a state, also when it consists of two phases.</summary>
    public double ValueIn(FlashResult state, Property property) => state.Boiling is { } boiling
        ? boiling[property]
        : Equation.At(state.Temperature, state.Density)[property];

    /// <summary>Whether a search has really found a state with the wanted property.</summary>
    public bool Has(FlashResult state, Property property, double value) =>
        ErrorOf(state, property, value) <= LargestError;

    /// <summary>Whether a state has the wanted property except for rounding.</summary>
    public bool IsExactly(FlashResult state, Property property, double value) =>
        ErrorOf(state, property, value) <= Rounding;

    private double ErrorOf(FlashResult state, Property property, double value) =>
        Math.Abs(ValueIn(state, property) - value) / Math.Max(SizeOf(property), Math.Abs(value));

    /// <summary>The vapour quality at which a mixture of the phases has the wanted property.</summary>
    /// <param name="phases">Liquid and vapour with any quality.</param>
    /// <param name="property">The molar property.</param>
    /// <param name="value">Its value.</param>
    public static double QualityOf(TwoPhaseProperties phases, Property property, double value)
    {
        double liquid = phases.Liquid[property];
        return (value - liquid) / (phases.Vapour[property] - liquid);
    }

    /// <summary>A typical size of an energy or entropy. The value itself depends on the choice of its zero.</summary>
    public double SizeOf(Property property) => property == Property.MolarEntropy
        ? Equation.GasConstant
        : Equation.GasConstant * Limits.CriticalTemperature;
}
