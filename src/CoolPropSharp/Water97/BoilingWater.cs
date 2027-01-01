namespace CoolPropSharp.Water97;

/// <summary>Liquid and vapour in equilibrium.</summary>
/// <param name="Liquid">The saturated liquid.</param>
/// <param name="Vapour">The saturated vapour.</param>
/// <param name="Quality">Mass of vapour divided by total mass, from 0 to 1.</param>
internal sealed record BoilingWater(UniformWater Liquid, UniformWater Vapour, double Quality)
{
    /// <summary>A quality this close to 0 or 1 is taken for a rounding error.</summary>
    private const double NegligibleQuality = 1e-10;

    /// <param name="pressure">In Pa.</param>
    /// <param name="quality">Vapour quality.</param>
    public static BoilingWater At(double pressure, double quality) => new(
        IndustrialFormulation.SaturatedAt(pressure, Side.Liquid),
        IndustrialFormulation.SaturatedAt(pressure, Side.Vapour),
        quality);

    /// <summary>The liquid or the vapour when the other phase is absent, otherwise null.</summary>
    public UniformWater? OnlyPhase =>
        Quality < NegligibleQuality ? Liquid
        : Quality > 1 - NegligibleQuality ? Vapour
        : null;

    /// <summary>In kg/m³. Volumes add up, densities do not.</summary>
    public double Density => 1 / Total(water => 1 / water.Density);

    /// <summary>Returns the amount per kilogram of the mixture, for example its enthalpy.</summary>
    public double Total(Func<UniformWater, double> property) => OnlyPhase is { } water
        ? property(water)
        : property(Vapour) * Quality + property(Liquid) * (1 - Quality);

    /// <summary>
    /// Returns the quality at which the mixture has a certain enthalpy or entropy, limited to the range from 0 to 1.
    /// </summary>
    public double QualityWhere(Func<UniformWater, double> property, double value)
    {
        double liquid = property(Liquid);
        return Math.Clamp((value - liquid) / (property(Vapour) - liquid), 0, 1);
    }
}
