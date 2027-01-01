using CoolPropSharp.Data;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.PureFluids.Equilibrium;

/// <summary>Approximate saturation curves. They give starting values for the calculations.</summary>
/// <param name="BubblePressure">Pressure in Pa at which a liquid starts to boil.</param>
/// <param name="DewPressure">Pressure in Pa at which a vapour starts to condense. Differs for blends only.</param>
/// <param name="LiquidDensity">In mol/m³.</param>
/// <param name="VapourDensity">In mol/m³.</param>
internal sealed record SaturationAncillaries(
    AncillaryCurve BubblePressure,
    AncillaryCurve DewPressure,
    AncillaryCurve LiquidDensity,
    AncillaryCurve VapourDensity)
{
    public static SaturationAncillaries Create(SaturationCurvesData data) => new(
        SaturationFactory.CreateAncillary(data.BubblePressure),
        SaturationFactory.CreateAncillary(data.DewPressure),
        SaturationFactory.CreateAncillary(data.LiquidDensity),
        SaturationFactory.CreateAncillary(data.VapourDensity));

    /// <summary>Evaluates one of the curves, or finds the temperature at which it has a value.</summary>
    /// <param name="output">The wanted property.</param>
    /// <param name="quality">0 for the liquid or 1 for the vapour.</param>
    /// <param name="input">The known property.</param>
    /// <param name="value">Its value.</param>
    /// <exception cref="UnsupportedInputException">There is no curve for these properties.</exception>
    public double Evaluate(Property output, double quality, Property input, double value)
    {
        AncillaryCurve CurveOf(Property property) => (property, quality) switch
        {
            (Property.Pressure, 0) => BubblePressure,
            (Property.Pressure, 1) => DewPressure,
            (Property.MolarDensity, 0) => LiquidDensity,
            (Property.MolarDensity, 1) => VapourDensity,
            _ => throw new UnsupportedInputException(
                $"There is no ancillary equation that relates {output} and {input} at the vapour quality {quality}. "
                + $"Possible are pressure and molar density at the qualities 0 and 1, as functions of temperature."),
        };

        return input == Property.Temperature
            ? CurveOf(output).At(value)
            : output == Property.Temperature
                ? CurveOf(input).TemperatureAt(value)
                : CurveOf(Property.Temperature).At(value);
    }
}
