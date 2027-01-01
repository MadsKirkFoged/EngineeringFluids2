using CoolPropSharp.HumidAir;

namespace CoolPropSharp;

/// <summary>
/// Humid air at one condition: a mixture of dry air and water vapour. A state never changes; a new condition is a new
/// state.
/// </summary>
/// <remarks>
/// <para>
/// A state follows from the pressure and two other known properties:
/// </para>
/// <code>
/// HumidAirState room = HumidAirState.At(
///     101_325,
///     HumidAirProperty.DryBulbTemperature, 298.15,
///     HumidAirProperty.RelativeHumidity, 0.5);
///
/// double water = room.HumidityRatio;                                    // kg of water per kg of dry air
/// double density = room.MassDensity;                                    // kg/m³
/// </code>
/// <para>
/// The pressure comes first, because every state needs it, and usually it stays the same for all states of a calculation.
/// </para>
/// <para>
/// One of the two others must be the dry-bulb temperature, the relative humidity, or a measure of the water content: humidity
/// ratio, mole fraction, partial pressure or dew point. The last one can be any property.
/// </para>
/// <para>
/// The model is ASHRAE RP-1485: S. Herrmann, H.-J. Kretzschmar and D. P. Gatley, HVAC&amp;R Research 15 (2009) 961. It
/// treats humid air as a real gas, and holds from 130 to 623.15 K and from 10 Pa to 10 MPa.
/// </para>
/// <para>
/// Air that contains more water than it can keep as vapour is calculated as if nothing condensed, and
/// <see cref="IsSupersaturated"/> says so. Its <see cref="RelativeHumidity"/> would be larger than 1 and is refused. As in
/// the original, such a state may also be the result of a search: with an enthalpy of 20 kJ/kg, air of 101325 Pa and
/// 0.0099 kg/kg has 268.5 K, but its dew point is 287.0 K.
/// </para>
/// </remarks>
public sealed class HumidAirState
{
    private readonly MoistAir _air;
    private readonly bool _checkLimits;

    private HumidAirState(MoistAir air, bool checkLimits)
    {
        _air = air;
        _checkLimits = checkLimits;
    }

    /// <summary>Total pressure in Pa.</summary>
    public double Pressure => _air.Pressure;

    /// <summary>Temperature of the air in K.</summary>
    public double DryBulbTemperature => _air.Temperature;

    /// <inheritdoc cref="HumidAirProperty.WetBulbTemperature"/>
    public double WetBulbTemperature => this[HumidAirProperty.WetBulbTemperature];

    /// <inheritdoc cref="HumidAirProperty.DewPointTemperature"/>
    public double DewPointTemperature => this[HumidAirProperty.DewPointTemperature];

    /// <inheritdoc cref="HumidAirProperty.HumidityRatio"/>
    public double HumidityRatio => _air.HumidityRatio;

    /// <inheritdoc cref="HumidAirProperty.WaterMoleFraction"/>
    public double WaterMoleFraction => _air.WaterFraction;

    /// <inheritdoc cref="HumidAirProperty.WaterPartialPressure"/>
    public double WaterPartialPressure => this[HumidAirProperty.WaterPartialPressure];

    /// <inheritdoc cref="HumidAirProperty.RelativeHumidity"/>
    public double RelativeHumidity => this[HumidAirProperty.RelativeHumidity];

    /// <summary>
    /// Whether the air contains more water than it can keep as vapour. In reality some of the water would condense as mist
    /// or on cold surfaces.
    /// </summary>
    public bool IsSupersaturated => _air.IsSupersaturated;

    /// <summary>Mass of humid air per volume in kg/m³.</summary>
    public double MassDensity => 1 / this[HumidAirProperty.VolumePerHumidAir];

    /// <inheritdoc cref="HumidAirProperty.VolumePerDryAir"/>
    public double VolumePerDryAir => this[HumidAirProperty.VolumePerDryAir];

    /// <inheritdoc cref="HumidAirProperty.EnthalpyPerDryAir"/>
    public double EnthalpyPerDryAir => this[HumidAirProperty.EnthalpyPerDryAir];

    /// <inheritdoc cref="HumidAirProperty.InternalEnergyPerDryAir"/>
    public double InternalEnergyPerDryAir => this[HumidAirProperty.InternalEnergyPerDryAir];

    /// <inheritdoc cref="HumidAirProperty.EntropyPerDryAir"/>
    public double EntropyPerDryAir => this[HumidAirProperty.EntropyPerDryAir];

    /// <inheritdoc cref="HumidAirProperty.IsobaricHeatCapacityPerDryAir"/>
    public double IsobaricHeatCapacityPerDryAir => this[HumidAirProperty.IsobaricHeatCapacityPerDryAir];

    /// <inheritdoc cref="HumidAirProperty.SpeedOfSound"/>
    public double SpeedOfSound => this[HumidAirProperty.SpeedOfSound];

    /// <inheritdoc cref="HumidAirProperty.Viscosity"/>
    public double Viscosity => this[HumidAirProperty.Viscosity];

    /// <inheritdoc cref="HumidAirProperty.ThermalConductivity"/>
    public double ThermalConductivity => this[HumidAirProperty.ThermalConductivity];

    /// <summary>Returns any property in SI units.</summary>
    /// <exception cref="OutOfRangeException">The property lies outside of the range of the model.</exception>
    /// <exception cref="SolutionNotFoundException">Humid air of this state does not have the property.</exception>
    public double this[HumidAirProperty property]
    {
        get
        {
            double value = _air[property];
            if (_checkLimits)
            {
                if (property == HumidAirProperty.RelativeHumidity && _air.IsSupersaturated)
                {
                    throw new OutOfRangeException(DescribeSupersaturation());
                }

                HumidAirLimits.CheckResult(property, value);
            }

            return value;
        }
    }

    /// <summary>Finds the state of humid air from its pressure and two other properties, given in any order.</summary>
    /// <param name="pressure">Total pressure in Pa.</param>
    /// <param name="first">The first known property.</param>
    /// <param name="firstValue">Its value in SI units.</param>
    /// <param name="second">The second known property.</param>
    /// <param name="secondValue">Its value in SI units.</param>
    /// <param name="checkLimits">
    /// Whether values outside of the range of the model are refused, both in the input and in the results. An unknown
    /// temperature is searched in this range in any case.
    /// </param>
    /// <exception cref="UnsupportedInputException">These two properties do not define a state.</exception>
    /// <exception cref="OutOfRangeException">A value lies outside of the range of the model.</exception>
    /// <exception cref="SolutionNotFoundException">There is no humid air with these properties.</exception>
    public static HumidAirState At(
        double pressure,
        HumidAirProperty first,
        double firstValue,
        HumidAirProperty second,
        double secondValue,
        bool checkLimits = true)
    {
        if (first == second || first == HumidAirProperty.Pressure || second == HumidAirProperty.Pressure)
        {
            throw new UnsupportedInputException(
                $"A state of humid air needs two different properties besides the pressure, not {first} and {second}.");
        }

        HumidAirLimits.CheckInput(HumidAirProperty.Pressure, pressure, checkLimits);
        HumidAirLimits.CheckInput(first, firstValue, checkLimits);
        HumidAirLimits.CheckInput(second, secondValue, checkLimits);

        MoistAir air = new StateFinder(HumidAirEquations.Shared, pressure)
            .Find(new KnownValue(first, firstValue), new KnownValue(second, secondValue));

        if (checkLimits)
        {
            HumidAirLimits.CheckResult(HumidAirProperty.DryBulbTemperature, air.Temperature);
            HumidAirLimits.CheckResult(HumidAirProperty.WaterMoleFraction, air.WaterFraction);
        }

        return new HumidAirState(air, checkLimits);
    }

    /// <summary>Temperature, pressure and humidity ratio, for example "Humid air, 298.15 K, 101325 Pa, 0.009926 kg/kg".</summary>
    public override string ToString() =>
        InvariantText.Of($"Humid air, {DryBulbTemperature:G8} K, {Pressure:G8} Pa, {HumidityRatio:G4} kg/kg");

    private string DescribeSupersaturation()
    {
        double possible = HumidAirConstants.HumidityRatioOf(_air.Conditions.SaturatedWaterFraction);
        string advice = DewPoint.TryFind(_air.Conditions.Equations, Pressure, WaterMoleFraction) is { } dewPoint
            ? InvariantText.Of($" Water condenses below the dew point of {dewPoint:F2} K.")
            : "";
        return InvariantText.Of(
            $"The air is supersaturated: at {DryBulbTemperature:G8} K it can hold {possible:G4} kg of water per kg of dry "
            + $"air, but contains {HumidityRatio:G4}.{advice}");
    }
}
