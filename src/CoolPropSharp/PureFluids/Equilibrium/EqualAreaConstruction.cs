using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids.Equilibrium;

/// <summary>
/// Finds liquid and vapour in equilibrium near the critical point, where Newton's method often fails.
/// </summary>
/// <remarks>
/// Below the critical temperature an isotherm of the equation of state forms a loop: with rising density the pressure
/// goes through a maximum and then a minimum. Maxwell showed that both phases are in equilibrium at the pressure that
/// cuts two equal areas from this loop, which is where their Gibbs energies agree. This pressure lies between the
/// minimum and the maximum, so it can be enclosed and found safely.
/// </remarks>
internal sealed class EqualAreaConstruction
{
    /// <summary>
    /// Factor between the densities at which the slope of the isotherm is tried.
    /// </summary>
    private const double DensityStep = 1.0005;

    private const int MaximumSteps = 2_000;

    /// <summary>
    /// A loop in which the pressure falls less than this, compared to its rise in an ideal gas, is too small to be
    /// solved. The densities of its two phases differ by less than 0.1 %.
    /// </summary>
    private const double NegligibleSlope = 1e-7;

    /// <summary>
    /// The pressure at which a cold fluid boils is far below that of the maximum. This is the smallest ratio of the two that
    /// is considered.
    /// </summary>
    private const double LowestPressure = 1e-20;

    private readonly EquationAtTemperature _isotherm;
    private readonly double _densityOfMaximum;
    private readonly double _densityOfMinimum;

    private EqualAreaConstruction(
        EquationAtTemperature isotherm, double densityOfMaximum, double densityOfMinimum)
    {
        _isotherm = isotherm;
        _densityOfMaximum = densityOfMaximum;
        _densityOfMinimum = densityOfMinimum;
    }

    /// <summary>
    /// Returns the densities of liquid and vapour in mol/m³, or null when the isotherm has no loop.
    /// </summary>
    /// <param name="equation">The equation of state.</param>
    /// <param name="temperature">In K, a little below the critical temperature.</param>
    /// <param name="criticalDensity">In mol/m³.</param>
    public static (double Liquid, double Vapour)? Solve(
        EquationOfState equation, double temperature, double criticalDensity)
    {
        EquationAtTemperature isotherm = equation.AtTemperature(temperature);
        double Slope(double density) => isotherm.PressureAt(density).First;

        double unstable = FindUnstableDensity(Slope, criticalDensity);
        return FindTurningPoint(Slope, unstable, 1 / DensityStep) is { } maximum
            && FindTurningPoint(Slope, unstable, DensityStep) is { } minimum
                ? new EqualAreaConstruction(isotherm, maximum, minimum).Solve()
                : null;
    }

    /// <summary>
    /// Returns the densities of liquid and vapour in mol/m³ at any temperature, or null when the isotherm has no loop. It
    /// takes longer, but needs no starting values and is not misled by more loops in between, which many equations have
    /// far below the critical temperature.
    /// </summary>
    /// <param name="equation">The equation of state.</param>
    /// <param name="temperature">In K, below the critical temperature.</param>
    /// <param name="thinnest">A density in mol/m³ far below that of the vapour.</param>
    /// <param name="densest">A density in mol/m³ above that of the liquid.</param>
    public static (double Liquid, double Vapour)? SolveBetween(
        EquationOfState equation, double temperature, double thinnest, double densest)
    {
        EquationAtTemperature isotherm = equation.AtTemperature(temperature);
        (double? maximum, double? minimum) = FindOutermostTurningPoints(isotherm, thinnest, densest);
        return maximum < minimum
            ? new EqualAreaConstruction(isotherm, maximum.Value, minimum.Value).Solve()
            : null;
    }

    /// <summary>
    /// The same for an isotherm with two loops, one after the other. Returns the densities for each loop on its own, if there
    /// are two. Whether these phases are stable is not checked.
    /// </summary>
    /// <inheritdoc cref="SolveBetween"/>
    public static IEnumerable<(double Liquid, double Vapour)> SolveEachOfTwoLoops(
        EquationOfState equation, double temperature, double thinnest, double densest)
    {
        const double Step = 1.002;
        EquationAtTemperature isotherm = equation.AtTemperature(temperature);
        double Slope(double density) => isotherm.PressureAt(density).First;
        (double? thinMaximum, double? denseMinimum) = FindOutermostTurningPoints(isotherm, thinnest, densest);
        if (thinMaximum is not { } first || denseMinimum is not { } last
            || FindTurningPoint(Slope, first * DensityStep, Step) is not { } thinMinimum
            || FindTurningPoint(Slope, last / DensityStep, 1 / Step) is not { } denseMaximum
            || thinMinimum >= denseMaximum)
        {
            yield break;
        }

        foreach ((double maximum, double minimum) in new[] { (first, thinMinimum), (denseMaximum, last) })
        {
            if (new EqualAreaConstruction(isotherm, maximum, minimum).Solve() is { } densities)
            {
                yield return densities;
            }
        }
    }

    private static (double? Maximum, double? Minimum) FindOutermostTurningPoints(
        EquationAtTemperature isotherm, double thinnest, double densest)
    {
        const double Step = 1.02;
        double Fall(double density) => -isotherm.PressureAt(density).First;
        return (FindTurningPoint(Fall, thinnest, Step), FindTurningPoint(Fall, densest, 1 / Step));
    }

    /// <summary>
    /// Returns the density in mol/m³ at which liquid and vapour have become the same, or null when the isotherm still
    /// has a loop.
    /// </summary>
    /// <inheritdoc cref="Solve(EquationOfState, double, double)"/>
    public static double? DensityOfMergedPhases(EquationOfState equation, double temperature, double criticalDensity)
    {
        EquationAtTemperature isotherm = equation.AtTemperature(temperature);
        double Slope(double density) => isotherm.PressureAt(density).First;

        double flattest = FindUnstableDensity(Slope, criticalDensity);
        flattest = Minimum.Golden(Slope, flattest / DensityStep, flattest * DensityStep);
        return Slope(flattest) >= -NegligibleSlope * equation.GasConstant * temperature ? flattest : null;
    }

    private (double Liquid, double Vapour)? Solve()
    {
        double highest = Pressure(_densityOfMaximum);
        double lowest = Math.Max(Pressure(_densityOfMinimum), highest * LowestPressure);
        RootResult pressure = BracketedRoot.Toms748(GibbsEnergyOfBoiling, lowest, highest);
        return pressure.Found
            ? (LiquidDensity(pressure.Root), VapourDensity(pressure.Root))
            : null;
    }

    private double Pressure(double density) => _isotherm.PressureAt(density).Pressure;

    /// <summary>
    /// Difference of g / (R·T) between vapour and liquid of the same pressure. It rises with pressure.
    /// </summary>
    private double GibbsEnergyOfBoiling(double pressure) =>
        GibbsEnergy(VapourDensity(pressure)) - GibbsEnergy(LiquidDensity(pressure));

    /// <summary>g / (R·T) without the part that only depends on temperature.</summary>
    private double GibbsEnergy(double density)
    {
        HelmholtzDerivatives alpha = _isotherm.ResidualAt(density);
        return alpha.Value + alpha.Delta + Math.Log(density);
    }

    private double VapourDensity(double pressure)
    {
        double thinner = _densityOfMaximum;
        while (Pressure(thinner) >= pressure)
        {
            thinner /= 2;
        }

        return DensityBetween(thinner, _densityOfMaximum, pressure);
    }

    private double LiquidDensity(double pressure)
    {
        double denser = _densityOfMinimum;
        while (Pressure(denser) <= pressure)
        {
            denser *= 1.05;
        }

        return DensityBetween(_densityOfMinimum, denser, pressure);
    }

    /// <summary>
    /// Returns the density in mol/m³ with the given pressure. If the ends do not enclose it, the turning points belong to
    /// different loops. Then the result is not a number, which ends the search for the pressure without a result.
    /// </summary>
    private double DensityBetween(double lower, double upper, double pressure)
    {
        if (lower == upper)
        {
            return lower; // The loop is so small that rounding puts the pressure outside of it.
        }

        // At the end of the range of pressures the density is the turning point itself.
        RootResult density = BracketedRoot.Toms748(
            x => Pressure(x) / pressure - 1, lower, upper, endResidualTolerance: 1e-15);
        return density.Found ? density.Root : double.NaN;
    }

    /// <summary>
    /// Returns the density where the pressure falls most. The published critical density is often not exactly that of
    /// the equation, so close to the critical temperature it may lie outside of the loop.
    /// </summary>
    private static double FindUnstableDensity(Func<double, double> slope, double criticalDensity)
    {
        const int Points = 400;
        const double Width = 0.4;
        return Enumerable.Range(0, Points + 1)
            .Select(i => criticalDensity * (1 + Width * ((double)i / Points - 0.5)))
            .MinBy(slope);
    }

    /// <summary>Walks from a density with a negative slope to the first one where it is positive.</summary>
    private static double? FindTurningPoint(Func<double, double> slope, double start, double factor)
    {
        double last = start;
        for (int i = 0; i < MaximumSteps && slope(last) < 0; i++)
        {
            double next = last * factor;
            if (slope(next) >= 0)
            {
                return BracketedRoot.Toms748(slope, Math.Min(last, next), Math.Max(last, next)).Root;
            }

            last = next;
        }

        return null;
    }
}
