using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Cubics;

/// <summary>Finds the state of a pure fluid for a pressure and density, enthalpy, entropy or internal energy.</summary>
/// <remarks>
/// The saturated states at the pressure show whether the fluid boils. If not, the temperature is searched on the side of the
/// liquid or of the gas, where all these properties change steadily.
/// </remarks>
internal sealed class CubicPressureFlash(PureCubic fluid)
{
    private readonly EquationOfState _equation = fluid.Equation;
    private readonly FluidLimits _limits = fluid.Limits;

    /// <param name="pressure">In Pa.</param>
    /// <param name="density">In mol/m³.</param>
    public FlashResult SolveWithDensity(double pressure, double density)
    {
        if (density >= fluid.DensityOfClosePacking)
        {
            throw NoSuchState(pressure, Property.MolarDensity, density);
        }

        SaturatedPhases? saturated = PhasesAt(pressure);
        if (saturated is { } phases
            && density <= phases.Liquid.Density
            && density >= phases.Vapour.Density)
        {
            return FlashResult.TwoPhase(_equation, phases, phases.QualityAtDensity(density));
        }

        RisingRoot root = RisingFunction.FindRoot(
            temperature =>
            {
                HomogeneousState state = _equation.At(temperature, density);
                return (state.Pressure - pressure, state.GradientOf(Property.Pressure).X);
            },
            fluid.LowestTemperature,
            TemperatureOfHighestPressure(density),
            _limits.CriticalTemperature,
            residualTolerance: 1e-13 * pressure);
        if (root.Position != RootPosition.InRange)
        {
            throw NoSuchState(pressure, Property.MolarDensity, density);
        }

        // Only where the saturation curve does not reach, liquid and vapour are not excluded yet.
        var state = new FlashResult(root.X, pressure, density, _limits.PhaseOf(root.X, pressure, density));
        return pressure < _limits.TriplePressure ? fluid.RequireStable(state) : state;
    }

    /// <param name="pressure">In Pa.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    public FlashResult SolveWithEnergy(double pressure, Property property, double value)
    {
        if (PhasesAt(pressure) is not { } points)
        {
            return SolveWithoutBoiling(pressure, property, value);
        }

        var phases = new TwoPhaseProperties(_equation, points, quality: 0);
        double quality = PureCubic.QualityOf(phases, property, value);

        // Rounding may move a saturated state out of the mixture, but not into the liquid or the gas either.
        FlashResult saturated = FlashResult.TwoPhase(new TwoPhaseProperties(phases, Math.Clamp(quality, 0, 1)));
        if (quality is >= 0 and <= 1 || fluid.IsExactly(saturated, property, value))
        {
            return saturated;
        }

        double boiling = points.Liquid.Temperature;
        return quality < 0
            ? Search(
                pressure,
                property,
                value,
                (fluid.LowestTemperature, boiling),
                StartFrom(phases.Liquid, property, value),
                temperature => fluid.DensitiesAt(temperature, pressure)[^1])
            : Search(
                pressure,
                property,
                value,
                (boiling, fluid.HighestTemperature),
                StartFrom(phases.Vapour, property, value),
                temperature => fluid.DensitiesAt(temperature, pressure)[0]);
    }

    /// <summary>The first temperature for a search: that of a saturated phase, corrected with its heat capacity.</summary>
    private double StartFrom(HomogeneousState phase, Property property, double value)
    {
        // At the critical point itself the heat capacity is infinite. This also happens at pressures just below it.
        if (phase.Temperature >= _limits.CriticalTemperature)
        {
            return _limits.CriticalTemperature;
        }

        double slope = phase.PartialDerivative(property, Property.Temperature, Property.Pressure);
        double start = phase.Temperature + (value - phase[property]) / slope;
        return double.IsFinite(start) ? start : _limits.CriticalTemperature;
    }

    /// <summary>Finds a state at a pressure above the critical one, or below the range of the saturation curve.</summary>
    private FlashResult SolveWithoutBoiling(double pressure, Property property, double value)
    {
        FlashResult state = Search(
            pressure,
            property,
            value,
            (fluid.LowestTemperature, fluid.HighestTemperature),
            _limits.CriticalTemperature,
            temperature => fluid.StableDensity(temperature, pressure));
        return fluid.Has(state, property, value)
            ? state
            : throw new OutOfRangeException(
                $"With {property} = {value}, the fluid consists of liquid and vapour. They cannot be calculated at {pressure} "
                + $"Pa, because the saturation curve starts at {_limits.TriplePressure} Pa.");
    }

    /// <summary>
    /// When the volume is constant, the pressure of a real fluid rises with temperature. But Soave's function for the
    /// attraction rises again at very high temperatures, and then the pressure falls. The search ends there. The heat
    /// capacity plays no role here, so its range does not matter.
    /// </summary>
    private double TemperatureOfHighestPressure(double density)
    {
        double SlopeOfPressure(double temperature) =>
            _equation.At(temperature, density).GradientOf(Property.Pressure).X;

        double highest = _limits.SearchTemperature;
        return SlopeOfPressure(highest) > 0
            ? highest
            : BracketedRoot.Toms748(SlopeOfPressure, _limits.CriticalTemperature, highest)
                .Require("the temperature with the highest pressure");
    }

    /// <summary>Liquid and vapour at a pressure, or null when the saturation curve does not reach it.</summary>
    private SaturatedPhases? PhasesAt(double pressure) =>
        pressure >= _limits.TriplePressure && pressure < _limits.CriticalPressure
            ? fluid.Saturation.AtPressure(pressure)
            : null;

    private FlashResult Search(
        double pressure,
        Property property,
        double value,
        (double Lower, double Upper) range,
        double start,
        Func<double, double> densityAt)
    {
        const double Accuracy = 1e-13;
        RisingRoot root = RisingFunction.FindRoot(
            temperature =>
            {
                HomogeneousState state = _equation.At(temperature, densityAt(temperature));
                double slope = state.PartialDerivative(property, Property.Temperature, Property.Pressure);
                return (state[property] - value, slope);
            },
            range.Lower,
            range.Upper,
            start,
            residualTolerance: Accuracy * fluid.SizeOf(property));
        if (root.Position != RootPosition.InRange)
        {
            throw NoSuchState(pressure, property, value);
        }

        double density = densityAt(root.X);
        return new FlashResult(root.X, pressure, density, _limits.PhaseOf(root.X, pressure, density));
    }

    private OutOfRangeException NoSuchState(double pressure, Property property, double value) => new(
        $"At {pressure} Pa, no temperature above {fluid.LowestTemperature} K in the range of the equation gives "
        + $"{property} = {value}.");
}
