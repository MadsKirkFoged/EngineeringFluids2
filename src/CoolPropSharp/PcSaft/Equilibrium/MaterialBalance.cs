using CoolPropSharp.Numerics;

namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>
/// The amounts of liquid and vapour, and their compositions, for given ratios K_i = y_i/x_i of the mole fractions: H. H.
/// Rachford and J. D. Rice, J. Petrol. Technol. 4 (1952) 19.
/// </summary>
/// <remarks>
/// The class of this name in <c>Mixtures/Equilibrium</c> solves the same equation with ln K_i. That does not work here, because
/// the K_i of an ion is zero.
/// </remarks>
internal static class MaterialBalance
{
    /// <summary>
    /// Returns the amounts of each component in one mole of liquid and of vapour. They only add up to 1 if the quality is
    /// the right one for these ratios.
    /// </summary>
    /// <param name="feed">z_i: mole fractions of both phases together.</param>
    /// <param name="ratios">K_i. An ion does not evaporate and has zero.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    public static (double[] Liquid, double[] Vapour) Split(
        ReadOnlySpan<double> feed, ReadOnlySpan<double> ratios, double quality)
    {
        var liquid = new double[feed.Length];
        var vapour = new double[feed.Length];
        for (int i = 0; i < feed.Length; i++)
        {
            liquid[i] = feed[i] / (1 - quality + quality * ratios[i]);
            vapour[i] = ratios[i] * liquid[i];
        }

        return (liquid, vapour);
    }

    /// <summary>
    /// Returns ln(sum y_i / sum x_i). It is zero if ratios and quality fit together. Too large ratios make it positive.
    /// </summary>
    /// <inheritdoc cref="Split"/>
    public static double Imbalance(ReadOnlySpan<double> feed, ReadOnlySpan<double> ratios, double quality)
    {
        (double[] liquid, double[] vapour) = Split(feed, ratios, quality);
        return Math.Log(vapour.Sum() / liquid.Sum());
    }

    /// <summary>
    /// Returns the quality for given ratios, or null if all components prefer the same phase. A quality below 0 or
    /// above 1 means that there is only one phase, but it still describes how far away the other one is.
    /// </summary>
    /// <inheritdoc cref="Split"/>
    public static double? FindQuality(ReadOnlySpan<double> feed, ReadOnlySpan<double> ratios)
    {
        double largest = 0;
        double smallest = double.PositiveInfinity;
        for (int i = 0; i < feed.Length; i++)
        {
            largest = Math.Max(largest, ratios[i]);
            smallest = Math.Min(smallest, ratios[i]);
        }

        if (largest <= 1 || smallest >= 1)
        {
            return null;
        }

        // Between these two limits all amounts are positive, and the function falls from plus to minus infinity.
        const double Margin = 1e-12;
        double lowest = -1 / (largest - 1);
        double highest = 1 / (1 - smallest);
        double[] z = feed.ToArray();
        double[] k = ratios.ToArray();
        RisingRoot root = RisingFunction.FindRoot(
            quality =>
            {
                double value = 0;
                double slope = 0;
                for (int i = 0; i < z.Length; i++)
                {
                    double term = (k[i] - 1) / (1 - quality + quality * k[i]);
                    value -= z[i] * term;
                    slope += z[i] * term * term;
                }

                return (value, slope);
            },
            lowest + Margin * (highest - lowest),
            highest - Margin * (highest - lowest),
            0.5 * (Math.Max(lowest, 0) + Math.Min(highest, 1)),
            residualTolerance: 1e-15);
        return root.X;
    }

    /// <summary>Returns the factor for all ratios that makes them fit to a quality. The pressure changes by it.</summary>
    /// <inheritdoc cref="Split"/>
    public static double FindScale(ReadOnlySpan<double> feed, ReadOnlySpan<double> ratios, double quality)
    {
        // With this range every ratio of vapour pressures that can occur is covered.
        const double Range = 1000;
        double[] z = feed.ToArray();
        double[] k = ratios.ToArray();
        double logScale = BracketedRoot.Brent(
            x => Math.Clamp(Imbalance(z, [.. k.Select(ratio => ratio * Math.Exp(x))], quality), -Range, Range),
            -Range / 2,
            Range / 2,
            absoluteTolerance: 1e-9,
            maximumEvaluations: 200).Require("an estimate of the pressure at which liquid and vapour exist");
        return Math.Exp(logScale);
    }

    /// <summary>Divides amounts by their sum.</summary>
    public static double[] Normalise(double[] amounts)
    {
        double sum = amounts.Sum();
        return [.. amounts.Select(amount => amount / sum)];
    }
}
