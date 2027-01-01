using static CoolPropSharp.HumidAir.HumidAirConstants;

namespace CoolPropSharp.HumidAir;

/// <summary>
/// Humid air as an ideal gas with constant heat capacities. It only tells an accurate search where to start.
/// </summary>
internal static class ApproximateAir
{
    /// <summary>In K. Dry air and liquid water have no enthalpy at this temperature.</summary>
    private const double ZeroOfEnthalpy = 273.15;

    // Heat capacities in J/(kg·K).
    private const double HeatCapacityOfAir = 1006;
    private const double HeatCapacityOfVapour = 1860;
    private const double HeatCapacityOfLiquid = 4190;
    private const double HeatCapacityOfIce = 2100;

    // In J/kg, at 0 °C.
    private const double HeatOfEvaporation = 2.501e6;
    private const double HeatOfFusion = 3.335e5;

    /// <summary>In J per kg of dry air.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="humidityRatio">In kg of water per kg of dry air.</param>
    public static double EnthalpyPerDryAir(double temperature, double humidityRatio) =>
        HeatCapacityOfAir * (temperature - ZeroOfEnthalpy) + humidityRatio * EnthalpyOfVapour(temperature);

    /// <summary>In J/kg.</summary>
    public static double EnthalpyOfVapour(double temperature) =>
        HeatOfEvaporation + HeatCapacityOfVapour * (temperature - ZeroOfEnthalpy);

    /// <summary>The enthalpy of liquid water or ice in J/kg.</summary>
    public static double CondensedEnthalpy(double temperature) => temperature > TriplePointTemperature
        ? HeatCapacityOfLiquid * (temperature - ZeroOfEnthalpy)
        : HeatCapacityOfIce * (temperature - ZeroOfEnthalpy) - HeatOfFusion;

    /// <summary>In kg of water per kg of dry air.</summary>
    /// <param name="water">Gives the vapour pressure.</param>
    /// <param name="temperature">In K, below the boiling temperature.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="relativeHumidity">From 0 to 1.</param>
    public static double HumidityRatio(
        CondensedWater water, double temperature, double pressure, double relativeHumidity) =>
        HumidityRatioOf(relativeHumidity * water.SaturationPressureAt(temperature) / pressure);
}
