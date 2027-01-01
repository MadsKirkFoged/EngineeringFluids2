namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Liquid and vapour in equilibrium.</summary>
/// <remarks>
/// They have the same temperature and pressure. Only in a blend that is treated as one fluid, such as air, is the
/// vapour slightly warmer at the same pressure, or has a slightly lower pressure at the same temperature.
/// </remarks>
/// <param name="Liquid">The boiling liquid.</param>
/// <param name="Vapour">The vapour above it.</param>
internal sealed record SaturatedPair(SaturatedPhase Liquid, SaturatedPhase Vapour)
{
    /// <summary>
    /// The vapour quality at which the mixture has the given enthalpy or entropy per kilogram. It is negative for a
    /// liquid and larger than 1 for a gas.
    /// </summary>
    public double QualityAt(Property property, double value)
    {
        double liquid = Liquid[property];
        return (value - liquid) / (Vapour[property] - liquid);
    }

    /// <summary>
    /// The vapour quality at which the mixture has a density in kg/m³. Volumes add up, not densities.
    /// </summary>
    public double QualityAtDensity(double density) =>
        (1 / density - 1 / Liquid.Density) / (1 / Vapour.Density - 1 / Liquid.Density);
}

/// <summary>A saturated liquid or a saturated vapour.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="Density">In kg/m³.</param>
/// <param name="Enthalpy">In J/kg.</param>
/// <param name="Entropy">In J/(kg·K).</param>
internal readonly record struct SaturatedPhase(
    double Temperature, double Pressure, double Density, double Enthalpy, double Entropy)
{
    /// <param name="property">Temperature or, per kilogram, density, enthalpy or entropy.</param>
    public double this[Property property] => property switch
    {
        Property.Temperature => Temperature,
        Property.MassDensity => Density,
        Property.MassEnthalpy => Enthalpy,
        Property.MassEntropy => Entropy,
        _ => throw new ArgumentOutOfRangeException(nameof(property), property, "There is no saturation curve for it."),
    };

    /// <summary>Takes the properties from a state.</summary>
    public static SaturatedPhase Of(FluidState state) =>
        new(
            state.Temperature,
            state.Pressure,
            state.MassDensity,
            state[Property.MassEnthalpy],
            state[Property.MassEntropy]);
}
