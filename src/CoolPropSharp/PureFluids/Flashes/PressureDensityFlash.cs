using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>Finds the state for a pressure and a density.</summary>
internal sealed class PressureDensityFlash(PureFluidEquations fluid)
{
    /// <summary>
    /// A density this close to that of a saturated phase, as a fraction, belongs to the saturated phase.
    /// </summary>
    /// <remarks>
    /// The original applies this limit to the vapour quality. That fails for a cold liquid, whose vapour is so thin
    /// that even a clearly compressed liquid has a quality of nearly zero. Listed in docs/DIFFERENCES.md as 03-17.2.
    /// </remarks>
    private const double SaturationMargin = 1e-9;

    /// <summary>Allowed relative difference of the pressure before the last step.</summary>
    private const double Tolerance = 1e-9;

    /// <summary>
    /// How far below the lowest temperature of a liquid a very dense one is searched, as a fraction of it.
    /// </summary>
    private const double LowestFraction = 0.5;

    private readonly FluidLimits _limits = fluid.Limits;
    private readonly ResultCheck _check = new(fluid);

    /// <param name="pressure">In Pa.</param>
    /// <param name="density">In mol/m³.</param>
    public FlashResult Solve(double pressure, double density)
    {
        _limits.ThrowIfTooDense(density);
        double lowest = fluid.Phases.LowestLiquidTemperature();
        if (!fluid.Phases.CanBoilAt(pressure))
        {
            bool isDense = density >= _limits.CriticalDensity && pressure > _limits.HighestSaturationPressure;
            double start = isDense ? 1.1 * _limits.CriticalTemperature : PengRobinsonTemperature(pressure, density);
            return Search(pressure, density, start, lowest, _limits.SearchTemperature);
        }

        // The triple-point pressure of the data does not fit exactly to the saturation curve. So a fluid with about this pressure
        // may already boil a little below the lowest temperature, or be a gas a little below its boiling point.
        SaturatedPhases phases = fluid.Saturation.AtPressure(pressure);
        if (density > phases.Liquid.Density * (1 + SaturationMargin))
        {
            double boiling = phases.Liquid.Temperature;
            return Search(pressure, density, start: boiling, Math.Min(lowest, boiling), boiling);
        }

        if (density < phases.Vapour.Density * (1 - SaturationMargin))
        {
            double condensing = phases.Vapour.Temperature;
            double start = Math.Max(PengRobinsonTemperature(pressure, density), condensing);
            return Search(pressure, density, start, Math.Min(lowest, condensing), _limits.SearchTemperature);
        }

        // The equations of some blends stop to distinguish liquid and gas shortly before the saturation curves end.
        return phases.Liquid.Density > phases.Vapour.Density
            ? FlashResult.TwoPhase(fluid.Equation, phases, phases.QualityAtDensity(density))
            : fluid.SinglePhase(phases.Liquid.Temperature, pressure, density);
    }

    private FlashResult Search(double pressure, double density, double start, double lowest, double highest)
    {
        HomogeneousState? state = FindState(pressure, density, start, lowest, highest);
        if (state is null && density > _limits.CriticalDensity)
        {
            // Like temperature and density, these inputs also accept a liquid colder than the range of the equation.
            state = FindState(pressure, density, lowest, LowestFraction * lowest, lowest);
        }

        return state is not null
            ? fluid.SinglePhase(state, pressure)
            : throw new OutOfRangeException(
                $"No stable fluid from {lowest} K to {highest} K has {pressure} Pa at a density of {density} mol/m³.");
    }

    /// <summary>Returns the state with a pressure and a density, or null when there is none in a range of temperatures.</summary>
    /// <remarks>
    /// At constant density the pressure of a stable fluid rises with temperature. Only in water colder than about 277 K it falls.
    /// Such a density belongs to two temperatures or, if water is never so dense at this pressure, to none. The warmer one is
    /// returned.
    /// </remarks>
    private HomogeneousState? FindState(double pressure, double density, double start, double lowest, double highest)
    {
        HomogeneousState StateAt(double temperature) => fluid.Equation.At(temperature, density);

        // A search also ends where the pressure only seems to rise through the wanted one, so its result is checked.
        HomogeneousState? Confirmed(double? temperature) =>
            temperature is { } found && StateAt(found) is var state
                && _check.HasPressure(state, pressure) && MayExist(state, pressure)
                ? state
                : null;

        HomogeneousState? result = Confirmed(FindNear(start, StateAt, pressure, lowest, highest, out bool isFalling));
        if (result is null)
        {
            result = Confirmed(FindRising(StateAt, pressure, lowest, highest));
            isFalling = result?.GradientOf(Property.Pressure).X < 0;
        }

        if (isFalling && result is { } hot && hot.Temperature > _limits.CriticalTemperature)
        {
            // Here the equation has no meaning any more, as that of nitrogen trifluoride at the density of a liquid.
            return Confirmed(FindNear(lowest, StateAt, pressure, lowest, hot.Temperature, out _)) ?? result;
        }

        if (result is not null || StateAt(lowest).GradientOf(Property.Pressure).X >= 0)
        {
            return result;
        }

        double turningPoint = Minimum.Golden(temperature => StateAt(temperature).Pressure, lowest, highest);
        return Confirmed(FindRising(StateAt, pressure, turningPoint, highest));
    }

    /// <summary>
    /// Whether a fluid is stable. This only has to be asked below the pressure of the triple point. There every density between
    /// those of a thin gas and a stretched liquid belongs to some temperature, but a fluid of this temperature would boil. At a
    /// higher pressure, the saturated phases have already told where such densities are. See 03-12.2 in docs/DIFFERENCES.md.
    /// </summary>
    /// <remarks>
    /// A gas is not compared with the saturated vapour, because the data of some fluids are not consistent: a blend begins to
    /// condense at a lower pressure than it stops to boil, and the published triple-point pressure of propylene glycol is far too
    /// high. But every real gas of such a low pressure is almost ideal.
    /// </remarks>
    private bool MayExist(HomogeneousState state, double pressure)
    {
        if (!fluid.Phases.IsBelowTriplePoint(pressure))
        {
            return true;
        }

        // A fluid whose attraction takes away more than half of its pressure is no thin gas.
        const double LowestCompressibility = 0.5;
        double idealPressure = state.Density * fluid.Equation.GasConstant * state.Temperature;
        bool isGas = state.Density < _limits.CriticalDensity && pressure > LowestCompressibility * idealPressure;

        // A liquid that is colder than the triple point is denser than the liquid there. But a lower pressure lets it expand a
        // little, and supercooled water expands when it gets colder. Both are less than 1 %.
        const double Expansion = 0.01;
        bool isLiquid = state.Temperature < _limits.LowestBoilingTemperature
            ? state.Density > (1 - Expansion) * fluid.ColdestLiquidDensity
            : _check.IsUniform(state);
        return state.IsStable && (isGas || isLiquid);
    }

    /// <summary>
    /// Finds the temperature in K from a starting value, and tells whether the pressure falls with temperature there. The search
    /// knows this already; asking the final state would take another evaluation of the equation.
    /// </summary>
    private static double? FindNear(
        double start,
        Func<double, HomogeneousState> stateAt,
        double pressure,
        double lowest,
        double highest,
        out bool isFalling)
    {
        // A density at rounding distance from saturation may need a temperature just outside of the range.
        const double Margin = 1e-6;
        double slope = 0;
        RootResult result = RootNearGuess.Halley(
            temperature =>
            {
                HomogeneousState state = stateAt(temperature);
                slope = state.GradientOf(Property.Pressure).X;
                return (state.Pressure / pressure - 1,
                    slope / pressure,
                    state.CurvatureOf(Property.Pressure).XX / pressure);
            },
            Math.Clamp(start, lowest, highest),
            Tolerance,
            lowest: lowest * (1 - Margin),
            highest: highest * (1 + Margin));
        isFalling = slope < 0;
        return result.Found ? result.Root : null;
    }

    /// <summary>Finds the temperature in K if the pressure rises throughout the range.</summary>
    private static double? FindRising(
        Func<double, HomogeneousState> stateAt, double pressure, double lowest, double highest)
    {
        RisingRoot root = RisingFunction.FindRoot(
            temperature =>
            {
                HomogeneousState state = stateAt(temperature);
                return (state.Pressure / pressure - 1, state.GradientOf(Property.Pressure).X / pressure);
            },
            lowest,
            highest,
            start: highest,
            Tolerance);
        return root.Position == RootPosition.InRange ? root.X : null;
    }

    /// <summary>
    /// Solves the equation of D.-Y. Peng and D. B. Robinson, Ind. Eng. Chem. Fundam. 15 (1976) 59, for the
    /// temperature in K. With x = sqrt(T/Tc) it is a quadratic equation a·x² + b·x + c = 0.
    /// </summary>
    private double PengRobinsonTemperature(double pressure, double density)
    {
        double w = fluid.AcentricFactor;
        double slope = 0.37464 + 1.54226 * w - 0.26992 * w * w;
        double energy = fluid.Equation.GasConstant * _limits.CriticalTemperature;
        double attraction = 0.457235 * energy * energy / _limits.CriticalPressure;
        double volume = 0.077796 * energy / _limits.CriticalPressure;

        double v = 1 / density;
        double attractivePressure = attraction / (v * v + 2 * volume * v - volume * volume);
        double a = energy / (v - volume) - attractivePressure * slope * slope;
        double b = 2 * attractivePressure * slope * (1 + slope);
        double c = -attractivePressure * (1 + slope) * (1 + slope) - pressure;

        double x = (-b + Math.Sqrt(b * b - 4 * a * c)) / (2 * a);
        return double.IsFinite(x) ? x * x * _limits.CriticalTemperature : _limits.CriticalTemperature;
    }
}
