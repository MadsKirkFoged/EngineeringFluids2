using CoolPropSharp.Numerics;

namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>Finds the temperature above which a single substance has no liquid.</summary>
internal static class PureCriticalPoint
{
    /// <summary>
    /// The packing fraction at the critical point of most substances. It separates what is called gas from what is called
    /// liquid where the critical density is not known.
    /// </summary>
    public const double TypicalPacking = 0.13;

    private static readonly double[] s_onlyComponent = [1];

    /// <summary>
    /// Returns the critical state, or null if the equation of the substance ends at a lower temperature.
    /// </summary>
    /// <param name="equation">The equation of one substance.</param>
    /// <exception cref="SolutionNotFoundException">No liquid was found at any temperature.</exception>
    public static UniformPhase? Find(PcSaftEquation equation)
    {
        // The lowest slope of the pressure over density is positive above the critical temperature, and negative below
        // it.
        const double Step = 0.9;
        const double LowestTemperature = 1;
        double SlopeAt(double temperature) => FindFlattest(equation, temperature).PressureSlope / temperature;

        double upper = Volatility.HighestBoilingTemperature(equation);
        if (SlopeAt(upper) < 0)
        {
            return null;
        }

        double lower = Step * upper;
        while (SlopeAt(lower) > 0)
        {
            (upper, lower) = (lower, Step * lower);
            if (lower < LowestTemperature)
            {
                throw new SolutionNotFoundException($"No critical point of {equation.Components[0]} was found.");
            }
        }

        double temperature = BracketedRoot.Brent(SlopeAt, lower, upper, absoluteTolerance: 1e-10 * upper)
            .Require($"the critical temperature of {equation.Components[0]}");
        return FindFlattest(equation, temperature);
    }

    /// <summary>The state in which the pressure changes least with density.</summary>
    private static UniformPhase FindFlattest(PcSaftEquation equation, double temperature)
    {
        const double LowestPacking = 0.02;
        const double HighestPacking = 0.35;
        SegmentChains chains = equation.ChainsAt(temperature, s_onlyComponent);
        double scale = PcSaftEquation.DensityAtPacking(1, chains);
        UniformPhase At(double density) => new(equation, chains, temperature, density, s_onlyComponent);
        return At(Minimum.Golden(
            density => At(density).PressureSlope, LowestPacking * scale, HighestPacking * scale));
    }
}
