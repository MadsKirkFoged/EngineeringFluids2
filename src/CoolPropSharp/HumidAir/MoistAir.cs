using static CoolPropSharp.HumidAir.HumidAirConstants;

namespace CoolPropSharp.HumidAir;

/// <summary>
/// Humid air of known temperature, pressure and amount of water. All its properties follow directly, without checks of
/// the range, and only wet bulb and dew point have to be searched.
/// </summary>
/// <remarks>
/// The model is that of S. Herrmann, H.-J. Kretzschmar and D. P. Gatley, HVAC&amp;R Research 15 (2009) 961 (ASHRAE
/// RP-1485). Energies are calculated per mole of humid air and converted at the end.
/// </remarks>
internal sealed class MoistAir
{
    /// <summary>
    /// The relative humidity of saturated air can exceed 1 by a rounding error. The original refuses it then: see
    /// 06-BUG-9 in docs/DIFFERENCES.md.
    /// </summary>
    private const double RoundingErrorOfRelativeHumidity = 1e-9;

    private readonly VirialEquation _equation;
    private readonly Lazy<double> _molarVolume;

    /// <param name="conditions">Temperature and pressure.</param>
    /// <param name="waterFraction">Mole fraction of water.</param>
    /// <exception cref="OutOfRangeException">The mole fraction is not possible.</exception>
    public MoistAir(Conditions conditions, double waterFraction)
    {
        if (!(waterFraction is >= 0 and < 1))
        {
            throw new OutOfRangeException(
                $"The water mole fraction of humid air must be from 0 to less than 1, but it is {waterFraction}.");
        }

        Conditions = conditions;
        WaterFraction = waterFraction;
        _equation = conditions.MixtureWith(waterFraction);
        _molarVolume = new(() => _equation.MolarVolumeOfGas(conditions.Pressure));
    }

    public Conditions Conditions { get; }

    public double Temperature => Conditions.Temperature;

    public double Pressure => Conditions.Pressure;

    /// <summary>Mole fraction of water.</summary>
    public double WaterFraction { get; }

    /// <summary>In kg of water per kg of dry air.</summary>
    public double HumidityRatio => HumidityRatioOf(WaterFraction);

    /// <summary>It is larger than 1 when the air is supersaturated.</summary>
    public double RelativeHumidity
    {
        get
        {
            double value = WaterFraction / Conditions.SaturatedWaterFraction;
            return value is > 1 and <= 1 + RoundingErrorOfRelativeHumidity ? 1 : value;
        }
    }

    /// <summary>Whether the air holds more water than it can keep as vapour, so that some of it should condense.</summary>
    public bool IsSupersaturated => RelativeHumidity > 1;

    /// <summary>In J per kg of dry air.</summary>
    public double EnthalpyPerDryAir => MolarEnthalpy * PerDryAir;

    /// <summary>Kilograms of humid air per mole.</summary>
    private double MolarMass => MolarMassOfWater * WaterFraction + MolarMassOfAir * (1 - WaterFraction);

    /// <summary>Moles of humid air per kilogram of humid air.</summary>
    private double PerHumidAir => 1 / MolarMass;

    /// <summary>Moles of humid air per kilogram of dry air.</summary>
    private double PerDryAir => (1 + HumidityRatio) / MolarMass;

    /// <summary>In m³/mol.</summary>
    private double MolarVolume => _molarVolume.Value;

    private double MolarEnthalpy =>
        MoleFractionAverage(Conditions.Air.Enthalpy, Conditions.Water.Enthalpy)
        + _equation.ResidualEnthalpy(MolarVolume);

    private double MolarInternalEnergy => MolarEnthalpy - Pressure * MolarVolume;

    /// <summary>
    /// The ideal-gas parts belong to the volume of dry air and to an ideal gas of the total pressure, not to the volume
    /// of the mixture. This contradicts thermodynamics for wet air of high pressure, but the published tables were
    /// made this way: see 06-BUG-1 in docs/DIFFERENCES.md.
    /// </summary>
    private double MolarEntropy
    {
        get
        {
            double air = Conditions.Air.EntropyAt(1 / Conditions.MolarVolumeOfDryAir);
            double water = Conditions.Water.EntropyAt(Pressure / (GasConstantOfWater * Temperature));
            double mixing = -GasConstant * (TimesLogarithm(WaterFraction) + TimesLogarithm(1 - WaterFraction));
            return ZeroPoints.EntropyShiftOfMixture
                + MoleFractionAverage(air, water)
                + mixing
                + _equation.ResidualEntropy(MolarVolume);
        }
    }

    private double MolarIsochoricHeatCapacity =>
        MoleFractionAverage(Conditions.Air.IsobaricHeatCapacity, Conditions.Water.IsobaricHeatCapacity)
        - GasConstant
        + _equation.ResidualIsochoricHeatCapacity(MolarVolume);

    /// <summary>cp - cv = -T·(dp/dT)²/(dp/dv) holds for every equation of state.</summary>
    private double MolarIsobaricHeatCapacity
    {
        get
        {
            double thermalPressure = _equation.PressurePerTemperature(MolarVolume);
            return MolarIsochoricHeatCapacity
                - Temperature * thermalPressure * thermalPressure / _equation.PressurePerVolume(MolarVolume);
        }
    }

    private double IsentropicExponent => -MolarIsobaricHeatCapacity / MolarIsochoricHeatCapacity
        * _equation.PressurePerVolume(MolarVolume) * MolarVolume / Pressure;

    /// <summary>Returns a property in SI units.</summary>
    /// <exception cref="FluidPropertyException">There is no such air or no such value.</exception>
    public double this[HumidAirProperty property] => property switch
    {
        HumidAirProperty.Pressure => Pressure,
        HumidAirProperty.DryBulbTemperature => Temperature,
        HumidAirProperty.WetBulbTemperature => WetBulb.TemperatureOf(this),
        HumidAirProperty.DewPointTemperature => DewPoint.TemperatureAt(Conditions.Equations, Pressure, WaterFraction),

        HumidAirProperty.HumidityRatio => HumidityRatio,
        HumidAirProperty.WaterMoleFraction => WaterFraction,
        HumidAirProperty.WaterPartialPressure => WaterFraction * Pressure,
        HumidAirProperty.RelativeHumidity => RelativeHumidity,

        HumidAirProperty.VolumePerDryAir => MolarVolume * PerDryAir,
        HumidAirProperty.VolumePerHumidAir => MolarVolume * PerHumidAir,
        HumidAirProperty.EnthalpyPerDryAir => EnthalpyPerDryAir,
        HumidAirProperty.EnthalpyPerHumidAir => MolarEnthalpy * PerHumidAir,
        HumidAirProperty.InternalEnergyPerDryAir => MolarInternalEnergy * PerDryAir,
        HumidAirProperty.InternalEnergyPerHumidAir => MolarInternalEnergy * PerHumidAir,
        HumidAirProperty.EntropyPerDryAir => MolarEntropy * PerDryAir,
        HumidAirProperty.EntropyPerHumidAir => MolarEntropy * PerHumidAir,
        HumidAirProperty.IsobaricHeatCapacityPerDryAir => MolarIsobaricHeatCapacity * PerDryAir,
        HumidAirProperty.IsobaricHeatCapacityPerHumidAir => MolarIsobaricHeatCapacity * PerHumidAir,
        HumidAirProperty.IsochoricHeatCapacityPerDryAir => MolarIsochoricHeatCapacity * PerDryAir,
        HumidAirProperty.IsochoricHeatCapacityPerHumidAir => MolarIsochoricHeatCapacity * PerHumidAir,

        HumidAirProperty.CompressibilityFactor => Pressure * MolarVolume / (GasConstant * Temperature),
        HumidAirProperty.SpeedOfSound => Math.Sqrt(IsentropicExponent * Pressure * MolarVolume / MolarMass),
        HumidAirProperty.IsentropicExponent => IsentropicExponent,

        HumidAirProperty.Viscosity => Conditions.Transport.ViscosityWith(WaterFraction),
        HumidAirProperty.ThermalConductivity => Conditions.Transport.ConductivityWith(WaterFraction),
        _ => throw new ArgumentOutOfRangeException(nameof(property), property, "There is no such property."),
    };

    private double MoleFractionAverage(double air, double water) =>
        (1 - WaterFraction) * air + WaterFraction * water;

    /// <summary>x·ln(x), which is zero for x = 0.</summary>
    private static double TimesLogarithm(double x) => x == 0 ? 0 : x * Math.Log(x);
}
