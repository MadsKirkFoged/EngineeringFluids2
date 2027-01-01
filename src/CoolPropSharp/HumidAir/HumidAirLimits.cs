using static CoolPropSharp.HumidAirProperty;

namespace CoolPropSharp.HumidAir;

/// <summary>The range of the humid-air model. It holds for inputs and for results.</summary>
internal static class HumidAirLimits
{
    /// <summary>In K, for dry bulb, wet bulb and dew point.</summary>
    public const double LowestTemperature = 130;

    /// <summary>In K, for dry bulb, wet bulb and dew point: 350 °C.</summary>
    public const double HighestTemperature = 623.15;

    /// <summary>In kg of water per kg of dry air.</summary>
    public const double HighestHumidityRatio = 10;

    /// <summary>In mol/mol. It belongs to the highest humidity ratio.</summary>
    public const double HighestWaterFraction = 0.94145;

    /// <summary>
    /// In Pa. Far above it, from about 15 MPa, there is cold air that has two dew points. The quick searches rely on there being only
    /// one, so they end here too.
    /// </summary>
    public const double HighestPressure = 1e7;

    private const double LowestPressure = 10;

    /// <summary>Checks a value that the user has given.</summary>
    /// <param name="property">What it is.</param>
    /// <param name="value">The value.</param>
    /// <param name="checkRange">Whether to check the range too. A value that is not a finite number is refused in any case.</param>
    /// <exception cref="OutOfRangeException">The value lies outside of the range, or it is not a finite number.</exception>
    public static void CheckInput(HumidAirProperty property, double value, bool checkRange)
    {
        if (checkRange || !double.IsFinite(value))
        {
            Check(property, value, InvariantText.Of($"the given value is {value}"));
        }
    }

    /// <summary>Checks a value that was calculated.</summary>
    /// <exception cref="OutOfRangeException">The value lies outside of the range, or it is not a number.</exception>
    public static void CheckResult(HumidAirProperty property, double value) =>
        Check(property, value, InvariantText.Of($"this air has {value}"));

    private static void Check(HumidAirProperty property, double value, string whatItIs)
    {
        (double lowest, double highest, string unit) = property switch
        {
            Pressure => (LowestPressure, HighestPressure, " Pa"),
            DryBulbTemperature or WetBulbTemperature or DewPointTemperature =>
                (LowestTemperature, HighestTemperature, " K"),
            HumidityRatio => (0, HighestHumidityRatio, " kg/kg"),
            WaterMoleFraction => (0, HighestWaterFraction, ""),
            RelativeHumidity => (0, 1, ""),
            _ => (double.MinValue, double.MaxValue, ""),
        };

        if (!double.IsFinite(value))
        {
            throw new OutOfRangeException($"{property} must be a finite number, but {whatItIs}.");
        }

        if (value < lowest || value > highest)
        {
            throw new OutOfRangeException(
                $"The model for humid air holds for {property} from {lowest} to {highest}{unit}, but {whatItIs}{unit}.");
        }
    }
}
