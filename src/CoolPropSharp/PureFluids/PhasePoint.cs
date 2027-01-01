using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.PureFluids;

/// <summary>A condition of one uniform phase.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="Density">In mol/m³.</param>
internal readonly record struct PhasePoint(double Temperature, double Pressure, double Density)
{
    /// <summary>
    /// The equation of state at this temperature, if the density was searched with it, or null. It saves preparing it again.
    /// </summary>
    public EquationAtTemperature? Isotherm { get; init; }
}

/// <summary>
/// A saturated liquid and a saturated vapour.
/// </summary>
/// <remarks>
/// In a pure fluid both have the same temperature and pressure. In a blend that is treated as one fluid, such as air,
/// they have the same pressure when they are in equilibrium, but the vapour is slightly warmer.
/// </remarks>
internal readonly record struct SaturatedPhases(PhasePoint Liquid, PhasePoint Vapour)
{
    /// <summary>Liquid and vapour of a pure fluid.</summary>
    public static SaturatedPhases At(double temperature, double pressure, double liquidDensity, double vapourDensity) =>
        new(new PhasePoint(temperature, pressure, liquidDensity), new PhasePoint(temperature, pressure, vapourDensity));

    /// <summary>The vapour quality at which the mixture has the given density. Volumes add up, not densities.</summary>
    public double QualityAtDensity(double density) =>
        (1 / density - 1 / Liquid.Density) / (1 / Vapour.Density - 1 / Liquid.Density);
}
