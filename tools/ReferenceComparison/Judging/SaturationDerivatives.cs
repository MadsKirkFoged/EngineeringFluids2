namespace ReferenceComparison.Judging;

/// <summary>
/// Derivatives along the saturation curve at constant quality, for a mixture of liquid and vapour. They are built from
/// the values for saturated liquid and saturated vapour, which the original calculates correctly.
/// </summary>
internal static class SaturationDerivatives
{
    /// <summary>
    /// Everything per mole or per kilogram is a mean of liquid and vapour, weighted with the quality, so its
    /// derivative is the same mean. For the density this holds for the volume, its reciprocal.
    /// </summary>
    /// <returns>Null where the rule does not apply: for heat capacities, for example, and for blends.</returns>
    public static double? OfMixture(Evidence evidence)
    {
        if (evidence.Fluid.IsPseudoPure
            || evidence.Ask("T") is not { } temperature
            || evidence.Ask("Q") is not { } quality)
        {
            return null;
        }

        string derivative = evidence.Question.Output;
        string property = derivative[2..derivative.IndexOf(')')];

        double? Liquid(string output) => evidence.For(output).AskAt(new Inputs("T", temperature, "Q", 0));
        double? Vapour(string output) => evidence.For(output).AskAt(new Inputs("T", temperature, "Q", 1));
        double? Mean(double? liquid, double? vapour) => (1 - quality) * liquid + quality * vapour;

        switch (property)
        {
            case "T" or "P" or "Tau" or "Hmolar" or "Hmass" or "Smolar" or "Smass" or "Umolar" or "Umass"
                or "Gmolar" or "Gmass":
                return Mean(Liquid(derivative), Vapour(derivative));

            case "Dmolar" or "Dmass" or "Delta":
                // With v = 1 / rho the derivative is dv = -drho / rho^2.
                double? volumeDerivative = Mean(
                    -Liquid(derivative) / Squared(Liquid(property)),
                    -Vapour(derivative) / Squared(Vapour(property)));
                return -Squared(evidence.Ask(property)) * volumeDerivative;

            default:
                return null;
        }
    }

    private static double? Squared(double? value) => value * value;
}
