namespace CoolPropSharp.Saturation;

/// <summary>
/// The equation of F. Simon and G. Glatzel, Z. anorg. allg. Chem. 178 (1929) 309: p = p0 + a ((T / T0)^c - 1).
/// </summary>
internal sealed class SimonMeltingPart(
    double referenceTemperature,
    double referencePressure,
    double coefficient,
    double exponent,
    double startTemperature,
    double endTemperature)
    : MeltingLinePart(startTemperature, endTemperature)
{
    /// <inheritdoc/>
    public override double PressureAt(double temperature) =>
        referencePressure + (coefficient * (Math.Pow(temperature / referenceTemperature, exponent) - 1));

    /// <summary>
    /// The melting temperature in K, or null when it is not between the reference temperature T0 and the end of
    /// this part.
    /// </summary>
    /// <remarks>
    /// The original also takes T0 and not the start temperature as the lower limit. This matters for propylene, whose
    /// two parts do not meet: pressures in between belong to the second part, continued downwards.
    /// </remarks>
    public override double? TemperatureAt(double pressure)
    {
        double ratio = Math.Pow(((pressure - referencePressure) / coefficient) + 1, 1 / exponent);
        double temperature = referenceTemperature * ratio;
        return temperature >= referenceTemperature && temperature <= End.Temperature ? temperature : null;
    }
}
