using CoolPropSharp.Numerics;

namespace CoolPropSharp.Water97;

/// <summary>
/// Finds the pressure of a mixture of liquid and vapour from its enthalpy and entropy, where the entropy is so low that
/// the IAPWS has published no equation.
/// </summary>
/// <remarks>
/// <para>
/// In a diagram of enthalpy over entropy, all mixtures with one temperature lie on a straight line from the saturated
/// liquid to the saturated vapour. At a fixed entropy such a line lies the higher, the higher the temperature is, up to
/// the temperature at which the mixture becomes a single phase. So exactly one line passes through a given state in the
/// two-phase region, and it can be bracketed with certainty.
/// </para>
/// <para>
/// The original solves the same two equations in another way, with a table of 96 pressures: see 07-B7 in
/// docs/DIFFERENCES.md.
/// </para>
/// </remarks>
internal static class MixtureSearch
{
    /// <summary>The published curves of the saturated phases have errors up to this size in J/kg.</summary>
    private const double ErrorOfPublishedCurves = 15;

    /// <summary>
    /// In K. The entropies searched here belong to saturated vapour that is hotter than 623.15 K. The search starts a
    /// little below.
    /// </summary>
    private const double LowestTemperatureOfVapour = 620;

    /// <summary>Returns the mixture, or null when the state is a single phase.</summary>
    /// <param name="enthalpy">In J/kg.</param>
    /// <param name="entropy">In J/(kg·K), below that of the saturated vapour at 623.15 K.</param>
    /// <exception cref="OutOfRangeException">The state is a mixture that contains ice.</exception>
    public static BoilingWater? Find(double enthalpy, double entropy)
    {
        // Cold compressed liquid has a lower entropy than any mixture. Most other single phases are far away from the
        // curve, and the comparison with it avoids the search.
        if (entropy < BoilingAt(WaterConstants.TripleTemperature).Liquid.Entropy
            || enthalpy >= SaturationEnthalpy.At(entropy) + ErrorOfPublishedCurves)
        {
            return null;
        }

        double DistanceAbove(double temperature) =>
            enthalpy - EnthalpyOfMixture(BoilingAt(temperature), entropy);

        double hottest = TemperatureOfSaturation(water => water.Entropy, entropy);
        if (DistanceAbove(hottest) >= 0)
        {
            return FindSaturatedPhase(enthalpy, entropy);
        }

        double temperature = BracketedRoot
            .Brent(DistanceAbove, WaterConstants.TripleTemperature, hottest)
            .Require($"the temperature of boiling water with {enthalpy} J/kg and {entropy} J/(kg·K)");
        BoilingWater boiling = BoilingAt(temperature);
        return boiling with { Quality = boiling.QualityWhere(water => water.Enthalpy, enthalpy) };
    }

    private static BoilingWater BoilingAt(double temperature) =>
        BoilingWater.At(SaturationLine.PressureAt(temperature), 0);

    /// <summary>
    /// The enthalpy on the straight line through the saturated phases, continued beyond them where necessary.
    /// </summary>
    private static double EnthalpyOfMixture(BoilingWater boiling, double entropy)
    {
        (UniformWater liquid, UniformWater vapour) = (boiling.Liquid, boiling.Vapour);
        double quality = (entropy - liquid.Entropy) / (vapour.Entropy - liquid.Entropy);
        return liquid.Enthalpy + quality * (vapour.Enthalpy - liquid.Enthalpy);
    }

    /// <summary>
    /// Returns the saturated liquid or vapour with this enthalpy, or null when its entropy is not the given one. A
    /// state very close to saturation counts as saturated, because rounding may have moved it, and because this search
    /// is more accurate than the published equations of a single phase.
    /// </summary>
    private static BoilingWater? FindSaturatedPhase(double enthalpy, double entropy)
    {
        BoilingWater boiling = BoilingAt(TemperatureOfSaturation(water => water.Enthalpy, enthalpy));
        double quality = boiling.QualityWhere(water => water.Enthalpy, enthalpy);

        // Not limited to the range from 0 to 1, because it measures the distance from saturation.
        (double liquid, double vapour) = (boiling.Liquid.Entropy, boiling.Vapour.Entropy);
        double qualityFromEntropy = (entropy - liquid) / (vapour - liquid);

        // The margins of the original: 2 mJ/kg near the critical point, and a quality of 1e-8 elsewhere.
        double margin = Math.Max(1e-8, 2e-3 / (boiling.Vapour.Enthalpy - boiling.Liquid.Enthalpy));
        return Math.Abs(qualityFromEntropy - quality) <= margin ? boiling with { Quality = quality } : null;
    }

    /// <summary>
    /// Returns the temperature at which the saturated liquid, or the saturated vapour, has this enthalpy or entropy.
    /// That of the liquid rises with temperature and that of the hot vapour falls. Both meet at the critical point,
    /// where the equations leave a small gap.
    /// </summary>
    private static double TemperatureOfSaturation(Func<UniformWater, double> property, double value)
    {
        const double Coldest = WaterConstants.TripleTemperature;
        const double Critical = WaterConstants.CriticalTemperature;

        BoilingWater critical = BoilingAt(Critical);
        if (value >= property(critical.Liquid) && value <= property(critical.Vapour))
        {
            return Critical;
        }

        RootResult result = value < property(critical.Liquid)
            ? BracketedRoot.Brent(t => property(BoilingAt(t).Liquid) - value, Coldest, Critical)
            : BracketedRoot.Brent(t => property(BoilingAt(t).Vapour) - value, LowestTemperatureOfVapour, Critical);
        return result.Require($"the temperature at which saturated water has an enthalpy or entropy of {value}");
    }
}
