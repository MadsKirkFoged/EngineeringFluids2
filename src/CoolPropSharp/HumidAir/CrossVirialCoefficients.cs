namespace CoolPropSharp.HumidAir;

/// <summary>
/// Virial coefficients for collisions between molecules of different kind: "a" is air and "w" is water.
/// </summary>
/// <remarks>
/// The correlations are part of the model of S. Herrmann, H.-J. Kretzschmar and D. P. Gatley, HVAC&amp;R Research 15
/// (2009) 961 (ASHRAE RP-1485).
/// </remarks>
/// <param name="AirWater">B for one molecule of each, in m³/mol.</param>
/// <param name="AirAirWater">C for two molecules of air and one of water, in m⁶/mol².</param>
/// <param name="AirWaterWater">C for one molecule of air and two of water, in m⁶/mol².</param>
internal readonly record struct CrossVirialCoefficients(
    TemperatureFunction AirWater, TemperatureFunction AirAirWater, TemperatureFunction AirWaterWater)
{
    private const double CubicMetresPerCubicCentimetre = 1e-6;

    /// <param name="temperature">In K.</param>
    public static CrossVirialCoefficients At(double temperature)
    {
        TemperatureFunction airWater = TemperatureFunction.PowerSum(
            temperature, unit: 100, (66.5687, -0.237), (-238.834, -1.048), (-176.755, -3.183));

        TemperatureFunction airAirWater = TemperatureFunction.PowerSum(
            temperature, unit: 1,
            (482.737, 0), (1.05678e5, -1), (-6.56394e7, -2), (2.94442e10, -3), (-3.19317e12, -4));

        TemperatureFunction exponent = TemperatureFunction.PowerSum(
            temperature, unit: 1, (-10.72887, 0), (3478.04, -1), (-3.83383e5, -2), (3.34060e7, -3));

        return new CrossVirialCoefficients(
            CubicMetresPerCubicCentimetre * airWater,
            CubicMetresPerCubicCentimetre * CubicMetresPerCubicCentimetre * airAirWater,
            -CubicMetresPerCubicCentimetre * exponent.Exponential());
    }
}
