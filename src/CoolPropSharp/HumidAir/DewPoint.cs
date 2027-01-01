using CoolPropSharp.Numerics;

namespace CoolPropSharp.HumidAir;

/// <summary>The temperature at which air becomes saturated when it is cooled at constant pressure.</summary>
internal static class DewPoint
{
    /// <summary>
    /// Below this temperature, in K, the model has no meaning. Air with such a dew point holds less than one water
    /// molecule among 10^13.
    /// </summary>
    private const double Lowest = HumidAirLimits.LowestTemperature;

    /// <summary>
    /// In K per Pa. The water content of saturated air rises with temperature, except for a small step down at 0 °C, where ice
    /// changes to liquid. It is a fraction of 9.5e-10 per Pa of the total pressure, and a temperature rise of 1.3e-8 K per Pa makes up
    /// for it. Further away the dew point is the only one, up to <see cref="HumidAirLimits.HighestPressure"/>.
    /// </summary>
    private const double WidthOfStep = 3e-8;

    /// <summary>
    /// Whether a temperature is so far away from 0 °C that no other one has saturated air with the same amount of water. This holds
    /// up to <see cref="HumidAirLimits.HighestPressure"/>.
    /// </summary>
    public static bool IsBesideStep(double temperature, double pressure) =>
        Math.Abs(temperature - HumidAirConstants.TriplePointTemperature) > WidthOfStep * pressure;

    /// <summary>The same as <see cref="TemperatureAt"/>, but null if there is no dew point.</summary>
    public static double? TryFind(HumidAirEquations equations, double pressure, double waterFraction)
    {
        try
        {
            return TemperatureAt(equations, pressure, waterFraction);
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }

    /// <summary>Returns the dew point in K, or the frost point when it is below 273.16 K.</summary>
    /// <param name="equations">The model.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="waterFraction">Mole fraction of water.</param>
    /// <exception cref="OutOfRangeException">The air is too dry.</exception>
    public static double TemperatureAt(HumidAirEquations equations, double pressure, double waterFraction) =>
        FindNearEstimate(equations, pressure, waterFraction)
        ?? SearchBetweenLimits(equations, pressure, waterFraction);

    /// <summary>
    /// How much more water saturated air of a temperature holds than the air. The logarithm of the vapour pressure is nearly a
    /// straight line, so a search takes few steps.
    /// </summary>
    private static double DifferenceAt(
        double temperature, HumidAirEquations equations, double pressure, double waterFraction) =>
        Math.Log(equations.At(temperature, pressure).SaturatedWaterFraction / waterFraction);

    /// <summary>Searches from the lowest temperature of the model to the boiling point.</summary>
    internal static double SearchBetweenLimits(HumidAirEquations equations, double pressure, double waterFraction)
    {
        CurvePoint PointAt(double temperature) =>
            new(temperature, DifferenceAt(temperature, equations, pressure, waterFraction));

        CurvePoint coldest = PointAt(Lowest);
        if (waterFraction == 0 || coldest.Y > 0)
        {
            throw new OutOfRangeException(
                $"Air with a water mole fraction of {waterFraction} at {pressure} Pa has no dew point above {Lowest} K.");
        }

        double boiling = equations.CondensedWater.SaturationTemperatureAt(pressure);
        return BracketedRoot.Brent(x => PointAt(x).Y, coldest, PointAt(boiling))
            .Require($"the dew point of air with a water mole fraction of {waterFraction} at {pressure} Pa");
    }

    /// <summary>
    /// Starts where pure water has the partial pressure as its vapour pressure. The dew point is a little lower, because saturated
    /// air holds a little more water than that.
    /// </summary>
    /// <returns>The dew point in K, or null if a thorough search is necessary.</returns>
    internal static double? FindNearEstimate(HumidAirEquations equations, double pressure, double waterFraction)
    {
        if (waterFraction is not (> 0 and < 1) || pressure > HumidAirLimits.HighestPressure)
        {
            return null;
        }

        try
        {
            CondensedWater water = equations.CondensedWater;
            double partialPressure = waterFraction * pressure;
            double highest = water.SaturationTemperatureAt(partialPressure);
            var estimate = EstimatedRoot.At(x => Math.Log(water.SaturationPressureAt(x) / partialPressure), highest);

            // The logarithm is close to a - b/T, which has this curvature.
            double curvature = 1 / highest;
            double? found = estimate.Refine(
                x => DifferenceAt(x, equations, pressure, waterFraction), Lowest, highest, curvature);
            return found is { } temperature && IsBesideStep(temperature, pressure) ? temperature : null;
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }
}
