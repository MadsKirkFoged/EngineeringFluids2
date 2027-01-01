namespace CoolPropSharp;

/// <summary>
/// The conditions to which a heating value and a volume of gas refer. Without them, neither has a meaning: between the usual
/// ones, heating values per volume differ by up to 7 %.
/// </summary>
/// <remarks>
/// In "25/0 °C", the first number is the temperature of the combustion and the second one that at which the volume is measured.
/// </remarks>
public sealed record ReferenceConditions
{
    private const double StandardAtmosphere = 101325;
    private const double ZeroCelsius = 273.15;

    /// <summary>60 °F in K.</summary>
    private const double SixtyFahrenheit = 519.67 / 1.8;

    /// <param name="combustionTemperature">
    /// Temperature in K at which the fuel and the air enter, and to which the products are cooled.
    /// </param>
    /// <param name="meteringTemperature">Temperature in K at which the volume of the gas is measured.</param>
    /// <param name="meteringPressure">Pressure in Pa at which the volume of the gas is measured.</param>
    /// <exception cref="OutOfRangeException">A value is not positive.</exception>
    public ReferenceConditions(
        double combustionTemperature, double meteringTemperature, double meteringPressure = StandardAtmosphere)
    {
        if (combustionTemperature is not (> 0 and < double.PositiveInfinity)
            || meteringTemperature is not (> 0 and < double.PositiveInfinity)
            || meteringPressure is not (> 0 and < double.PositiveInfinity))
        {
            throw new OutOfRangeException(
                $"There are no reference conditions with a combustion at {combustionTemperature} K and a volume at "
                + $"{meteringTemperature} K and {meteringPressure} Pa.");
        }

        CombustionTemperature = combustionTemperature;
        MeteringTemperature = meteringTemperature;
        MeteringPressure = meteringPressure;
    }

    /// <summary>25/0 °C and 101325 Pa.</summary>
    public static ReferenceConditions Celsius25And0 { get; } = new(ZeroCelsius + 25, ZeroCelsius);

    /// <summary>25/20 °C and 101325 Pa.</summary>
    public static ReferenceConditions Celsius25And20 { get; } = new(ZeroCelsius + 25, ZeroCelsius + 20);

    /// <summary>20/20 °C and 101325 Pa.</summary>
    public static ReferenceConditions Celsius20And20 { get; } = new(ZeroCelsius + 20, ZeroCelsius + 20);

    /// <summary>15/15 °C and 101325 Pa.</summary>
    public static ReferenceConditions Celsius15And15 { get; } = new(ZeroCelsius + 15, ZeroCelsius + 15);

    /// <summary>0/0 °C and 101325 Pa.</summary>
    public static ReferenceConditions Celsius0And0 { get; } = new(ZeroCelsius, ZeroCelsius);

    /// <summary>
    /// 60/60 °F and 101325 Pa, which is 14.696 psia. Contracts in the United States often name another pressure.
    /// </summary>
    public static ReferenceConditions Fahrenheit60And60 { get; } = new(SixtyFahrenheit, SixtyFahrenheit);

    /// <summary>Temperature of the combustion in K.</summary>
    public double CombustionTemperature { get; }

    /// <summary>Temperature in K at which the volume of the gas is measured.</summary>
    public double MeteringTemperature { get; }

    /// <summary>Pressure in Pa at which the volume of the gas is measured.</summary>
    public double MeteringPressure { get; }
}
