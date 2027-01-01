using CoolPropSharp.HighPressureWater;
using CoolPropSharp.Water97;

namespace CoolPropSharp;

/// <summary>
/// Liquid water from 240 K to 500 K and up to 2300 MPa. Its fluid string is "BOLLENGIER::Water".
/// </summary>
/// <remarks>
/// <para>
/// O. Bollengier, J. M. Brown and G. H. Shaw, Thermodynamics of pure liquid water, J. Chem. Phys. 151 (2019) 054501,
/// doi:10.1063/1.5097179. Use it for pressures above 100 MPa and for supercooled water. There it is more accurate than
/// the scientific equation of state, which ends at 1000 MPa.
/// </para>
/// <para>
/// The model describes only the liquid, so a state needs pressure and temperature. It does not know where water boils
/// or freezes. Enthalpy and entropy have the zero that the authors chose, which is not that of the other models of
/// water: at the triple point they are 71.23 J/kg and 0.258 J/(kg·K).
/// </para>
/// </remarks>
public sealed class HighPressureWaterModel : FluidModel
{
    private const double MinimumTemperature = 240;
    private const double MaximumTemperature = 500;

    /// <summary>The last knot of the published spline, 2300.5999999999995 MPa, in Pa.</summary>
    private const double MaximumPressure = 2300.5999999999995 * Megapascal;

    private const double Megapascal = 1e6;

    // In this corner there were no measurements, and the surface is partly unphysical.
    private const double MaximumTemperatureOfCorner = 255;
    private const double MinimumPressureOfCorner = 1500e6;

    /// <inheritdoc/>
    public override string Name => "Water";

    /// <inheritdoc/>
    public override double MolarMass => WaterConstants.MolarMass;

    /// <inheritdoc/>
    /// <remarks>No phase can be imposed, because the model describes only the liquid.</remarks>
    public override HighPressureWaterState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null) =>
        (first, second) switch
        {
            _ when imposedPhase is not null => throw new UnsupportedInputException(
                "The high-pressure model of water describes only the liquid, so no phase can be imposed."),
            (Property.Temperature, Property.Pressure) => Liquid(firstValue, secondValue),
            (Property.Pressure, Property.Temperature) => Liquid(secondValue, firstValue),
            _ => throw new UnsupportedInputException(
                $"The high-pressure model of water calculates a state only from temperature and pressure, not from "
                + $"{first} and {second}."),
        };

    /// <inheritdoc/>
    public override double Constant(Property property) => property switch
    {
        Property.MolarMass => MolarMass,
        Property.GasConstant => 8.31446261815324,
        Property.TriplePointTemperature => WaterConstants.TripleTemperature,
        Property.MinimumTemperature => MinimumTemperature,
        Property.MaximumTemperature => MaximumTemperature,
        Property.MaximumPressure => MaximumPressure,
        _ => throw new PropertyNotAvailableException(
            $"The high-pressure model of water does not contain the constant {property}."),
    };

    private HighPressureWaterState Liquid(double temperature, double pressure)
    {
        RequireInRange(temperature, pressure);
        UniformWater water = GibbsEnergySurface.At(temperature, pressure);

        // A stable liquid shrinks under pressure and needs heat to become warmer. A NaN fails both comparisons.
        bool isStable = water is { DensityPerPressure: > 0, IsochoricHeatCapacity: > 0 }
            && double.IsFinite(water.SpeedOfSound);
        return isStable
            ? new HighPressureWaterState(this, water)
            : throw new OutOfRangeException(
                $"The high-pressure model of water is not physical at {temperature} K and {pressure} Pa.");
    }

    private static void RequireInRange(double temperature, double pressure)
    {
        if (temperature is not (>= MinimumTemperature and <= MaximumTemperature)
            || pressure is not (>= 0 and <= MaximumPressure))
        {
            throw new OutOfRangeException(
                $"The high-pressure model of water is valid from {MinimumTemperature} K to {MaximumTemperature} K and "
                + $"from 0 to {MaximumPressure / Megapascal:0.#} MPa, not at {temperature} K and "
                + $"{pressure / Megapascal} MPa.");
        }

        if (temperature <= MaximumTemperatureOfCorner && pressure >= MinimumPressureOfCorner)
        {
            throw new OutOfRangeException(
                $"The high-pressure model of water is not valid up to {MaximumTemperatureOfCorner} K when the pressure "
                + $"is {MinimumPressureOfCorner / Megapascal} MPa or more, so not at {temperature} K and "
                + $"{pressure / Megapascal} MPa.");
        }
    }
}
