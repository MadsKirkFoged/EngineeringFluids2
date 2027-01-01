namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>What a flash calculation finds: one uniform phase, or liquid and vapour.</summary>
/// <param name="Pressure">In Pa.</param>
/// <param name="Phase">The phase.</param>
/// <param name="Uniform">The only phase, or null.</param>
/// <param name="Pair">Liquid and vapour, or null.</param>
internal sealed record FlashResult(double Pressure, Phase Phase, UniformPhase? Uniform, PhasePair? Pair)
{
    public static FlashResult Of(PhasePair pair) => new(pair.Pressure, Phase.TwoPhase, null, pair);

    /// <param name="phase">The uniform phase.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="name">Its name.</param>
    public static FlashResult Of(UniformPhase phase, double pressure, Phase name) => new(pressure, name, phase, null);
}

/// <summary>Finds a state from two known properties.</summary>
internal interface IFlash
{
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    FlashResult AtTemperatureAndPressure(double temperature, double pressure);

    /// <summary>The same if the phase is known. It may be metastable.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="isLiquid">Whether the denser or the lighter one of two phases is meant.</param>
    FlashResult AtTemperatureAndPressure(double temperature, double pressure, bool isLiquid);

    /// <param name="temperature">In K.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    FlashResult AtTemperatureAndQuality(double temperature, double quality);

    /// <param name="pressure">In Pa.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    FlashResult AtPressureAndQuality(double pressure, double quality);

    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³, of all phases together.</param>
    FlashResult AtTemperatureAndDensity(double temperature, double density);

    /// <summary>The same if the phase is known to be uniform, whether it is stable or not.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="name">The name of the phase.</param>
    FlashResult AtTemperatureAndDensity(double temperature, double density, Phase name);
}
