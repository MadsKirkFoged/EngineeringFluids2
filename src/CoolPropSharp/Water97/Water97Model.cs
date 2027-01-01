using CoolPropSharp.Water97;

namespace CoolPropSharp;

/// <summary>
/// Water and steam described by the industrial formulation of 1997, IAPWS-IF97. Its fluid string is "IF97::Water".
/// </summary>
/// <remarks>
/// <para>
/// The formulation was made for power plants. It is much faster than the scientific equation of state of water, and
/// agrees with it within about 0.1 % for the density and 0.2 % for the heat capacity in most of its range. It is valid
/// from 273.15 K to 1073.15 K up to 100 MPa, and up to 2273.15 K and 50 MPa when temperature and pressure are given.
/// </para>
/// <para>
/// A state can be created from pressure and temperature, from the vapour quality and one of them, from pressure and
/// enthalpy or entropy, and from enthalpy and entropy. The last three use the published equations for the temperature,
/// which are accurate to 25 mK. The enthalpy of a state created from pressure and enthalpy is that at this
/// temperature, so it can differ from the input by the corresponding amount.
/// </para>
/// <para>
/// Sources: IAPWS R7-97(2012), SR2-01(2014), SR3-03(2014), SR4-04(2014), SR5-05(2016), R12-08, R15-11 and
/// R1-76(2014).
/// </para>
/// </remarks>
public sealed class Water97Model : FluidModel
{
    /// <inheritdoc/>
    public override string Name => "Water";

    /// <inheritdoc/>
    public override double MolarMass => WaterConstants.MolarMass;

    /// <inheritdoc/>
    /// <remarks>
    /// The imposed phase selects the side of the saturation line when temperature and pressure are given and the
    /// pressure is within 0.0033 % of the vapour pressure. Elsewhere it has no effect.
    /// </remarks>
    public override Water97State StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null)
    {
        (KnownProperty a, KnownProperty b) = KnownProperty.Sort(
            InMassUnits(first, firstValue), InMassUnits(second, secondValue));
        WaterCondition condition = (a.Property, b.Property) switch
        {
            (Property.Temperature, Property.Pressure) =>
                PressureTemperatureFlash.Solve(b.Value, a.Value, imposedPhase),

            // The state keeps the temperature that was given, without the rounding error of the way back.
            (Property.Temperature, Property.MassQuality) =>
                Saturated(SaturationLine.PressureAt(a.Value), b.Value) with { Temperature = a.Value },
            (Property.Pressure, Property.MassQuality) => Saturated(a.Value, b.Value),

            (Property.Pressure, Property.MassEnthalpy) =>
                PressureCaloricFlash.FromEnthalpy.Solve(a.Value, b.Value),
            (Property.Pressure, Property.MassEntropy) =>
                PressureCaloricFlash.FromEntropy.Solve(a.Value, b.Value),
            (Property.MassEnthalpy, Property.MassEntropy) => EnthalpyEntropyFlash.Solve(a.Value, b.Value),

            _ => throw new UnsupportedInputException(
                $"The industrial formulation of water cannot calculate a state from {first} and {second}. It needs "
                + $"pressure with temperature, vapour quality, enthalpy or entropy, or temperature with vapour quality, "
                + $"or enthalpy with entropy."),
        };
        return new Water97State(this, condition);
    }

    /// <inheritdoc/>
    public override double Constant(Property property) => property switch
    {
        Property.MolarMass => MolarMass,
        Property.GasConstant => WaterConstants.GasConstant * MolarMass,
        Property.AcentricFactor => AcentricFactor,
        Property.CriticalTemperature => WaterConstants.CriticalTemperature,
        Property.CriticalPressure => WaterConstants.CriticalPressure,
        Property.CriticalMassDensity => WaterConstants.CriticalDensity,
        Property.CriticalMolarDensity => WaterConstants.CriticalDensity / MolarMass,
        Property.TriplePointTemperature => WaterConstants.TripleTemperature,
        Property.TriplePointPressure => WaterConstants.TriplePressure,
        Property.MinimumTemperature => WaterConstants.MinimumTemperature,
        Property.MaximumTemperature => WaterConstants.MaximumTemperature,

        // The original reports this pressure, although states exist down to 611.2126 Pa.
        Property.MinimumPressure => WaterConstants.TriplePressure,
        Property.MaximumPressure => WaterConstants.MaximumPressure,
        _ => throw new PropertyNotAvailableException(
            $"The industrial formulation of water does not contain the constant {property}."),
    };

    /// <summary>From its definition: the vapour pressure at 0.7 times the critical temperature.</summary>
    private static double AcentricFactor =>
        -1 - Math.Log10(
            SaturationLine.PressureAt(0.7 * WaterConstants.CriticalTemperature) / WaterConstants.CriticalPressure);

    private static WaterCondition Saturated(double pressure, double quality) => quality is >= 0 and <= 1
        ? WaterCondition.OfBoiling(BoilingWater.At(pressure, quality))
        : throw new OutOfRangeException($"The vapour quality must be from 0 to 1, but is {quality}.");

    /// <summary>Converts an input to the mass units of the formulation.</summary>
    private static KnownProperty InMassUnits(Property property, double value)
    {
        // Liquid and vapour of a pure substance have the same molar mass, so both qualities are the same.
        (Property mass, double factor) = property == Property.MolarQuality
            ? (Property.MassQuality, 1)
            : MolarBasis.OfMolar(property, WaterConstants.MolarMass);
        return KnownProperty.Finite(property, value) with { Property = mass, Value = value * factor };
    }
}
