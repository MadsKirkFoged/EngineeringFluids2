using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// The material balance of a mixture that has split into liquid and vapour.
/// </summary>
/// <remarks>
/// H. H. Rachford and J. D. Rice, J. Petrol. Technol. 4 (1952) 19. With K_i = y_i / x_i and the vapour quality Q the balance
/// z_i = (1 - Q)·x_i + Q·y_i gives x_i = z_i / (1 - Q + Q·K_i). What remains is to find the Q for which both compositions add
/// up to 1.
/// </remarks>
internal static class MaterialBalance
{
    /// <summary>The amounts of the components in one mole of liquid. They add up to 1 only for the right quality.</summary>
    /// <param name="whole">The composition of the whole mixture.</param>
    /// <param name="logRatios">ln K_i.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    public static double[] LiquidAmounts(Composition whole, double[] logRatios, double quality) =>
        [.. logRatios.Select((logRatio, i) => whole[i] / Denominator(logRatio, quality))];

    /// <summary>The same for one mole of vapour.</summary>
    /// <remarks>The factor K_i is included in the denominator, because it can be too large for a number.</remarks>
    public static double[] VapourAmounts(Composition whole, double[] logRatios, double quality) =>
        [.. logRatios.Select((logRatio, i) => whole[i] / ((1 - quality) * Math.Exp(-logRatio) + quality))];

    /// <summary>
    /// Finds the vapour quality. If the ratios are such that everything is liquid or everything is vapour, it is 0 or 1.
    /// </summary>
    public static double QualityOf(Composition whole, double[] logRatios)
    {
        // A component with such a ratio is in one phase only. Even larger ones, whose exponential has no finite value, change
        // nothing.
        const double Extreme = 200;
        const double Precision = 1e-15;
        return Difference(0) <= 0 ? 0
            : Difference(1) >= 0 ? 1
            : BracketedRoot.Brent(Difference, 0, 1, Precision).Require("the vapour quality for given ratios K");

        // The difference between both sums falls steadily with the quality.
        double Difference(double quality)
        {
            double sum = 0;
            for (int i = 0; i < whole.Count; i++)
            {
                sum += Contribution(whole[i], Math.Clamp(logRatios[i], -Extreme, Extreme), quality);
            }

            return sum;
        }
    }

    /// <summary>1 - Q + Q·K_i.</summary>
    private static double Denominator(double logRatio, double quality) => 1 - quality + quality * Math.Exp(logRatio);

    /// <summary>y_i - x_i, in a form that neither large nor small ratios spoil.</summary>
    private static double Contribution(double fraction, double logRatio, double quality) => logRatio > 0
        ? fraction * (1 - Math.Exp(-logRatio)) / ((1 - quality) * Math.Exp(-logRatio) + quality)
        : fraction * (Math.Exp(logRatio) - 1) / Denominator(logRatio, quality);
}
