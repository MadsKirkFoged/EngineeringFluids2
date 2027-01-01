namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Finds liquid and vapour in equilibrium. Every state from tables needs this, so it has to be fast.</summary>
internal interface ISaturation
{
    /// <summary>
    /// Returns liquid and vapour at a pressure in Pa, or null when they are not in equilibrium there.
    /// </summary>
    SaturatedPair? AtPressure(double pressure);

    /// <summary>
    /// Returns liquid and vapour at a temperature in K, or null when they are not in equilibrium there.
    /// </summary>
    SaturatedPair? AtTemperature(double temperature);
}
