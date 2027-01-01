namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>
/// Checks a result without any knowledge about how it was found: both phases must have the same pressure and
/// fugacities, and together they must contain what was given.
/// </summary>
internal static class EquilibriumCheck
{
    /// <exception cref="SolutionNotFoundException">The result is not an equilibrium.</exception>
    public static void ThrowIfWrong(PhasePair pair, ReadOnlySpan<double> feed)
    {
        const double LargestError = 1e-7;
        double error = Math.Max(ErrorOfPressure(pair.Liquid, pair.Pressure), ErrorOfPressure(pair.Vapour, pair.Pressure));
        for (int i = 0; i < feed.Length; i++)
        {
            double x = pair.Liquid.Fractions[i];
            double y = pair.Vapour.Fractions[i];
            error = Math.Max(error, Math.Abs((1 - pair.Quality) * x + pair.Quality * y - feed[i]));
            if (y > 0)
            {
                double liquidFugacity = Math.Log(x) + pair.Liquid.EscapingTendencyOf(i);
                double vapourFugacity = Math.Log(y) + pair.Vapour.EscapingTendencyOf(i);
                error = Math.Max(error, Math.Abs(liquidFugacity - vapourFugacity));
            }
        }

        if (!(error <= LargestError))
        {
            throw new SolutionNotFoundException(
                $"The calculated phases at {pair.Temperature} K and {pair.Pressure} Pa are not in equilibrium: one condition "
                + $"has the relative error {error:G3}.");
        }
    }

    /// <summary>
    /// The pressure error as a relative error of density. The pressure of a cold liquid itself has too few correct
    /// digits.
    /// </summary>
    private static double ErrorOfPressure(UniformPhase phase, double pressure) =>
        Math.Abs((phase.Pressure - pressure) / (phase.PressureSlope * phase.Density));
}
