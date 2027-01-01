namespace ReferenceComparison.Judging;

/// <summary>
/// The third virial coefficient C from its definition, p / (rho·R·T) = 1 + B·rho + C·rho² + ...
/// </summary>
/// <remarks>
/// The original evaluates C at 1e-12 of the reducing density. Its formula for the second derivative of alphar subtracts
/// nearly equal numbers there, which leaves only three to six correct digits. The first derivative of alphar has no
/// such problem, and its slope at zero density is C as well.
/// </remarks>
internal static class ThirdVirialCoefficient
{
    /// <summary>Reduced density where the original evaluates its virial coefficients.</summary>
    private const double NearlyZero = 1e-12;

    /// <summary>Largest step in reduced density. It is halved until rounding is worse than curvature.</summary>
    private const double LargestDensityStep = 1e-2;

    private const int Halvings = 14;

    /// <summary>Relative. The difference over six points has about six digits for a very cold gas.</summary>
    private const double AgreementBeyondDoubt = 1e-8;

    /// <summary>
    /// The coefficient from differences. Null where the two libraries agree so well that these are too rough to decide
    /// between them.
    /// </summary>
    /// <param name="evidence">The disagreement about the coefficient or its change with temperature.</param>
    /// <param name="rightTemperature">The temperature of the state, or null when it is not known.</param>
    public static double? RightValue(Evidence evidence, double? rightTemperature)
    {
        double difference = Math.Abs(evidence.Ours.Value - evidence.Original.Value);
        if (evidence.Original.IsValue && difference <= AgreementBeyondDoubt * Math.Abs(evidence.Original.Value))
        {
            return null;
        }

        if (rightTemperature is not { } temperature || evidence.Ask("rhomolar_reducing") is not { } reducingDensity)
        {
            return null;
        }

        // An imposed phase keeps the original from looking for a boiling fluid.
        double? SlopeOf(string output) => SlopeAtStart(distance => evidence.For(output)
            .AskAt(new Inputs("T", temperature, "Dmolar", (NearlyZero + distance) * reducingDensity, "gas")));

        // The virial equation gives (du/drho) at constant T = -R T² (dB/dT + rho dC/dT + ...). This avoids differences
        // between temperatures.
        return evidence.Question.Output.Equals("CVIRIAL", StringComparison.OrdinalIgnoreCase)
            ? SlopeOf("dalphar_ddelta_consttau") / (reducingDensity * reducingDensity)
            : SlopeOf("d(Umolar)/d(Dmolar)|T")
                / (-evidence.Fluid.GasConstant * temperature * temperature * reducingDensity);
    }

    /// <summary>
    /// The ordinary size of the coefficient, or of its change with temperature. Both are zero at some temperatures, and
    /// a relative difference has no meaning near them.
    /// </summary>
    public static double NaturalSize(Evidence evidence)
    {
        double coefficient = 1 / (evidence.Fluid.CriticalMolarDensity * evidence.Fluid.CriticalMolarDensity);
        return evidence.Question.Output.Equals("CVIRIAL", StringComparison.OrdinalIgnoreCase)
            ? coefficient
            : coefficient / evidence.Ask("T") ?? 0;
    }

    /// <summary>A difference over six points.</summary>
    private static double? SlopeAtStart(Func<double, double?> function)
    {
        double? atZero = function(0);
        return FiniteDifference.WithBestStep(
            step => (-137 * atZero + 300 * function(step) - 300 * function(2 * step) + 200 * function(3 * step)
                - 75 * function(4 * step) + 12 * function(5 * step)) / (60 * step),
            LargestDensityStep,
            Halvings);
    }
}
