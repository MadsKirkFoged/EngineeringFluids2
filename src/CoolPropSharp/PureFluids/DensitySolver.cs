using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;
using CoolPropSharp.PureFluids.Equilibrium;

namespace CoolPropSharp.PureFluids;

/// <summary>
/// Finds the density for a temperature and a pressure.
/// </summary>
/// <remarks>
/// Below the critical temperature an equation of state has several densities for the same pressure: that of the liquid,
/// that of the gas, and unstable ones in between. The phase tells which one is wanted.
/// </remarks>
/// <param name="reducingDensity">The reducing density of the equation of state in mol/m³.</param>
/// <param name="limits">Its range.</param>
/// <param name="ancillaries">Saturation densities as starting values.</param>
/// <param name="cubic">A simpler equation that gives starting values for gases.</param>
/// <param name="transitions">Chooses the stable phase if the equation can have two transitions, or null for all others.</param>
internal sealed class DensitySolver(
    double reducingDensity,
    FluidLimits limits,
    SaturationAncillaries ancillaries,
    SoaveRedlichKwong cubic,
    TwoTransitions? transitions = null)
{
    /// <summary>Allowed relative difference of the pressure before the last step.</summary>
    private const double Tolerance = 1e-9;

    /// <summary>
    /// The last step to a density may not be larger than this fraction. Next to the critical point the pressure hardly
    /// depends on the density, so the right pressure alone does not make sure that the density is right.
    /// </summary>
    private const double DensityTolerance = 1e-7;

    /// <summary>
    /// Range in which the density of a liquid is searched, as multiples of that of the saturated liquid.
    /// </summary>
    public const double LowestLiquid = 0.9;

    private const double HighestLiquid = 1.3;

    /// <summary>
    /// Below the triple point a solution under this multiple of the density of the saturated liquid means nothing. It is lower than
    /// <see cref="LowestLiquid"/>, because a blend with a cubic equation keeps the curve of its accurate one, and that of Soave,
    /// Redlich and Kwong makes the cold liquid of some refrigerants up to 16 % too thin.
    /// </summary>
    private const double ThinnestColdLiquid = 0.7;

    /// <summary>
    /// Densities up to this multiple of the reducing density are searched first at supercritical temperatures. At higher ones some
    /// equations lose their meaning.
    /// </summary>
    private const double NarrowRange = 3;

    /// <summary>Returns the density in mol/m³ of a phase.</summary>
    /// <param name="isotherm">The equation of state at the temperature.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="phase">Any single phase.</param>
    /// <exception cref="SolutionNotFoundException">The phase cannot exist at these conditions.</exception>
    public double Solve(EquationAtTemperature isotherm, double pressure, Phase phase) =>
        Find(isotherm, pressure, phase)
            .Require($"a density for the phase {phase} at {isotherm.Temperature} K and {pressure} Pa");

    /// <summary>
    /// Returns the density in mol/m³ of the stable phase. Only an equation with two transitions can have a more stable phase than
    /// the one that <see cref="Solve"/> finds.
    /// </summary>
    /// <param name="isotherm">The equation of state at the temperature.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="phase">The phase, which was not imposed.</param>
    /// <param name="guess">First guess in mol/m³, or null.</param>
    /// <exception cref="SolutionNotFoundException">The phase cannot exist at these conditions.</exception>
    public double SolveStable(EquationAtTemperature isotherm, double pressure, Phase phase, double? guess = null) =>
        transitions?.FindStableDensity(isotherm, pressure)
        ?? (guess is { } near ? SolveNear(isotherm, pressure, phase, near) : Solve(isotherm, pressure, phase));

    /// <summary>Like <see cref="Solve"/>, but returns null when the phase cannot exist at these conditions.</summary>
    public double? TrySolve(EquationAtTemperature isotherm, double pressure, Phase phase) =>
        Find(isotherm, pressure, phase) is { Found: true } result ? result.Root : null;

    private RootResult Find(EquationAtTemperature isotherm, double pressure, Phase phase) => phase switch
    {
        Phase.Liquid => FindLiquid(isotherm, pressure),

        // This can only be an imposed phase. Below the critical pressure it is a liquid, which may be superheated.
        Phase.SupercriticalLiquid
            when isotherm.Temperature <= limits.CriticalTemperature && pressure < limits.CriticalPressure =>
            FindLiquid(isotherm, pressure),
        Phase.SupercriticalLiquid when isotherm.Temperature <= limits.CriticalTemperature =>
            FindSupercriticalLiquid(isotherm, pressure),

        // This can only be an imposed phase. So cold a fluid of this pressure has a single density all the same.
        Phase.Supercritical or Phase.SupercriticalGas
            when isotherm.Temperature <= limits.CriticalTemperature && pressure > limits.CriticalPressure =>
            FindSupercriticalLiquid(isotherm, pressure),
        _ => FindGas(isotherm, pressure, phase),
    };

    /// <summary>
    /// Returns the density in mol/m³ that a search from a first guess leads to. Without success it searches as if there
    /// were no guess.
    /// </summary>
    /// <param name="isotherm">The equation of state at the temperature.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="phase">The expected phase.</param>
    /// <param name="guess">First guess in mol/m³.</param>
    /// <remarks>
    /// Between the densities of gas and liquid some equations have extra solutions without a meaning. For a liquid they
    /// are recognised by a density well below that of the saturated liquid.
    /// </remarks>
    /// <exception cref="SolutionNotFoundException">The phase cannot exist at these conditions.</exception>
    public double SolveNear(EquationAtTemperature isotherm, double pressure, Phase phase, double guess)
    {
        RootResult result = Householder(isotherm, pressure, guess);
        bool isTrusted = result.Found
            && !IsOnWrongBranch(isotherm, result.Root, phase)
            && (phase != Phase.Liquid || result.Root > LowestLiquid * SaturatedLiquidDensity(isotherm.Temperature));
        return isTrusted ? result.Root : Solve(isotherm, pressure, phase);
    }

    private RootResult FindGas(EquationAtTemperature isotherm, double pressure, Phase phase)
    {
        double guess = cubic.DensityOfGas(isotherm.Temperature, pressure);
        RootResult result = Householder(isotherm, pressure, guess);
        bool mayBeLiquid = phase != Phase.Gas && isotherm.Temperature <= limits.CriticalTemperature;
        if (result.Found && !IsOnWrongBranch(isotherm, result.Root, phase)
            && !(mayBeLiquid && IsUnstable(isotherm, result.Root)))
        {
            return result;
        }

        if (isotherm.Temperature > limits.CriticalTemperature)
        {
            return FindAboveCriticalTemperature(isotherm, pressure, lowest: guess / 2);
        }

        // Start again from a gas so thin that it certainly is one.
        const double ThinGas = 1e-6;
        result = Householder(isotherm, pressure, ThinGas);

        // The original also accepts a liquid here: see 03-12.1 in docs/DIFFERENCES.md.
        if (result.Found && !IsReachedByCompression(isotherm, result.Root))
        {
            result = RootResult.NotFound("At this pressure there is no gas.");
        }

        // If a supercritical fluid was imposed below the critical point, gas and liquid are both allowed.
        return !result.Found && mayBeLiquid ? FindLiquid(isotherm, pressure) : result;
    }

    /// <summary>
    /// The pressure of a supercritical fluid rises steadily with density, so there is exactly one solution. But at several times the
    /// critical density some equations lose their meaning, so the narrow range is first.
    /// </summary>
    private RootResult FindAboveCriticalTemperature(EquationAtTemperature isotherm, double pressure, double lowest)
    {
        RootResult narrow = SearchBelow(NarrowRange * reducingDensity);
        if (narrow.Found)
        {
            return narrow;
        }

        RootResult wide = SearchBelow(5 * reducingDensity);
        if (wide.Found)
        {
            return wide;
        }

        // The pressure of hot nitrogen trifluoride is negative at the ends of both ranges. A thin gas is still found below them.
        RootResult thin = SearchBelow(reducingDensity);
        return thin.Found ? thin : wide;

        RootResult SearchBelow(double highest) => BracketedRoot.Toms748(
            density => new PressureDifference(isotherm, pressure).At(density).Value,
            Math.Min(FluidLimits.NearlyZeroDensity, lowest),
            Math.Min(highest, limits.HighestDensity));
    }

    /// <summary>
    /// Whether a gas reaches a density when it is compressed at constant temperature. Its pressure rises on the whole
    /// way. The solutions beyond a maximum of the pressure belong to a liquid or have no meaning.
    /// </summary>
    public bool IsReachedByCompression(EquationAtTemperature isotherm, double density)
    {
        const int Points = 50;
        return density <= limits.CriticalDensity
            && Enumerable.Range(1, Points)
                .All(i => isotherm.PressureAt(density * i / Points).First >= 0);
    }

    /// <summary>
    /// Whether a liquid reaches a density when it expands at constant temperature. Its pressure falls on the whole way,
    /// even below zero. A thinner liquid is unstable.
    /// </summary>
    /// <param name="isotherm">The equation of state at the temperature.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="saturated">Density of the saturated liquid in mol/m³.</param>
    public bool IsReachedByExpansion(EquationAtTemperature isotherm, double density, double saturated)
    {
        const int Points = 50;
        bool IsStable(double at) => isotherm.PressureAt(at).First >= 0;
        return density >= saturated
            ? IsStable(density)
            : Enumerable.Range(0, Points).All(i => IsStable(density + (saturated - density) * i / Points));
    }

    private bool IsUnstable(EquationAtTemperature isotherm, double density) =>
        !IsReachedByCompression(isotherm, density)
        && !IsReachedByExpansion(isotherm, density, SaturatedLiquidDensity(isotherm.Temperature));

    /// <summary>
    /// Returns the density in mol/m³ of the boiling liquid of a blend, or null when there is no liquid at these
    /// conditions.
    /// </summary>
    /// <remarks>
    /// Close to the critical point the density of the gas is so near that a search in both directions could find it.
    /// The liquid is the densest solution, so the second attempt goes downwards.
    /// </remarks>
    /// <param name="isotherm">The equation of state at the temperature.</param>
    /// <param name="pressure">Bubble pressure in Pa.</param>
    public double? TrySolveBoilingLiquid(EquationAtTemperature isotherm, double pressure)
    {
        RootResult result = FindNearSaturatedLiquid(isotherm, pressure);
        result = result.Found ? result : FindDensestLiquid(isotherm, pressure);
        return result.Found ? result.Root : null;
    }

    private RootResult FindLiquid(EquationAtTemperature isotherm, double pressure)
    {
        RootResult result = FindNearSaturatedLiquid(isotherm, pressure);
        if (!result.Found)
        {
            double saturated = SaturatedLiquidDensity(isotherm.Temperature);
            result = BracketedRoot.Toms748(
                density => new PressureDifference(isotherm, pressure).At(density).Value,
                LowestLiquid * saturated,
                HighestLiquid * saturated);
        }

        return result.Found ? result : FindDensestLiquid(isotherm, pressure);
    }

    private RootResult FindNearSaturatedLiquid(EquationAtTemperature isotherm, double pressure)
    {
        double saturated = SaturatedLiquidDensity(isotherm.Temperature);
        RootResult result = RootNearGuess.Halley(new PressureDifference(isotherm, pressure), saturated, Tolerance);

        // Far below the triple point the equation can return huge numbers of both signs at a lower density.
        return result.Found
            && ((isotherm.Temperature < limits.TripleTemperature && result.Root < ThinnestColdLiquid * saturated)
                || IsOnWrongBranch(isotherm, result.Root, Phase.Liquid))
            ? RootResult.NotFound("The density does not belong to a liquid.")
            : result;
    }

    private RootResult FindDensestLiquid(EquationAtTemperature isotherm, double pressure)
    {
        double saturated = SaturatedLiquidDensity(isotherm.Temperature);
        return FindInSteps(
            density => new PressureDifference(isotherm, pressure).At(density).Value,
            HighestLiquid * saturated,
            LowestLiquid * saturated,
            step: 1 / 1.01);
    }

    /// <summary>
    /// Above the critical pressure, but below the critical temperature, the density is at least that of the saturated
    /// liquid. The highest pressures compress a liquid to a multiple of its critical density.
    /// </summary>
    private RootResult FindSupercriticalLiquid(EquationAtTemperature isotherm, double pressure)
    {
        double saturated = SaturatedLiquidDensity(isotherm.Temperature);
        double lowest = 0.99 * saturated;

        RootResult result = Householder(isotherm, pressure, saturated);
        if (result.Found && result.Root >= lowest && result.Root <= limits.DensestOrdinaryLiquid
            && !IsOnWrongBranch(isotherm, result.Root, Phase.Liquid))
        {
            return result;
        }

        double Difference(double density) => new PressureDifference(isotherm, pressure).At(density).Value;
        result = BracketedRoot.Toms748(Difference, lowest, limits.DensestLiquid);
        if (result.Found)
        {
            return result;
        }

        // Small steps upwards, because the equation may have no meaning at densities far above the wanted one. Close to
        // the critical point the fitted density of the saturated liquid may be too high. Then steps downwards help.
        result = FindInSteps(Difference, lowest, 100 * lowest, step: 1.05);
        result = result.Found ? result : FindInSteps(Difference, lowest, lowest / 2, step: 1 / 1.05);

        // The equation of nitrogen trifluoride loses its meaning when the cold liquid is compressed by only 3 %.
        return result.Found ? result : FindInSteps(Difference, lowest, 1.1 * lowest, step: 1.002);
    }

    /// <summary>
    /// Whether a state above the critical pressure lies in the range where equations have a single solution. This is stricter than
    /// <see cref="Solve"/>, which also accepts denser fluids at supercritical temperatures. A fast search that ends there leaves
    /// the decision to the thorough one.
    /// </summary>
    public bool IsOrdinaryAboveCriticalPressure(HomogeneousState state) =>
        state.Temperature > limits.CriticalTemperature
            ? state.Density <= NarrowRange * reducingDensity
            : state.Density <= limits.DensestLiquid && state.SecondDensityDerivativeOf(Property.Pressure) >= 0;

    /// <summary>
    /// Goes from one density towards another until the pressure rises through the wanted one. Near the critical point
    /// it may also fall through it, but such a fluid is unstable.
    /// </summary>
    private static RootResult FindInSteps(Func<double, double> difference, double from, double to, double step)
    {
        if (!(from > 0))
        {
            return RootResult.NotFound("Steps by a factor never leave a density of zero.");
        }

        for (double density = from; (density < to) == (from < to); density *= step)
        {
            (double low, double high) = step > 1 ? (density / step, density) : (density * step, density);
            if (difference(low) < 0 && difference(high) >= 0)
            {
                return BracketedRoot.Toms748(difference, low, high);
            }
        }

        return RootResult.NotFound("The pressure never rises through the wanted one.");
    }

    /// <summary>Returns the density of the boiling liquid from the fitted curve, in mol/m³.</summary>
    /// <remarks>
    /// The curve may end just below the critical temperature, because that of the equation of state differs slightly
    /// from the published one. Far below the triple point it leads to negative densities. A liquid that is so cold has
    /// about the density that it has at the triple point.
    /// </remarks>
    public double SaturatedLiquidDensity(double temperature) => ancillaries.LiquidDensity.At(
        Math.Clamp(temperature, limits.TripleTemperature, ancillaries.LiquidDensity.HighestTemperature));

    private static RootResult Householder(EquationAtTemperature isotherm, double pressure, double guess) => RootNearGuess.Householder(
        new PressureDifference(isotherm, pressure),
        guess,
        Tolerance,
        lowest: 0,
        relativeStepTolerance: DensityTolerance);

    /// <summary>
    /// The pressure rises with density. It does so ever faster in a liquid, and ever more slowly in a gas. At several
    /// times the density of a liquid some equations have solutions at which it falls.
    /// </summary>
    private static bool IsOnWrongBranch(EquationAtTemperature isotherm, double density, Phase phase)
    {
        // Who searches for a density usually needs the whole state afterwards, and the isotherm remembers it.
        HomogeneousState state = isotherm.StateAt(density);
        double first = state.GradientOf(Property.Pressure).Y;
        double second = state.SecondDensityDerivativeOf(Property.Pressure);
        return phase switch
        {
            Phase.Liquid or Phase.SupercriticalLiquid => first < 0 || second < 0,
            Phase.Gas => first < 0 || second > 0,
            _ => first < 0,
        };
    }

    /// <summary>The relative difference between the pressure of the equation and the wanted one, as a function of the density.</summary>
    private readonly struct PressureDifference(EquationAtTemperature isotherm, double pressure) : ISmoothFunction
    {
        public (double Value, double First, double Second, double Third) At(double density)
        {
            PressureAndSlopes p = isotherm.PressureAt(density);
            return ((p.Pressure - pressure) / pressure, p.First / pressure, p.Second / pressure, p.Third / pressure);
        }
    }
}
