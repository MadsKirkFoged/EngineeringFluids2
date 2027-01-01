using CoolPropSharp.Numerics;
using static CoolPropSharp.HumidAir.HumidAirConstants;

namespace CoolPropSharp.HumidAir;

/// <summary>
/// Water of one temperature that evaporates into passing air until the air is saturated and has the same temperature.
/// </summary>
/// <remarks>
/// No heat comes from outside. So the enthalpy of the air, together with that of the water it takes up, is the enthalpy
/// of the saturated air. The temperature for which this holds is the wet-bulb temperature of the air.
/// </remarks>
internal sealed class WetBulb
{
    /// <summary>In J per kg of dry air. A smaller surplus is a rounding error.</summary>
    public const double RoundingErrorOfSurplus = 1e-7;

    /// <summary>
    /// In J per kg of dry air. At 0 °C the condensed water changes from ice to liquid. The surplus jumps there by much
    /// more than this.
    /// </summary>
    private const double LargestSurplus = 1e-2;

    /// <summary>
    /// In K. The search for a wet-bulb temperature starts here, if the equations have a solution there.
    /// </summary>
    private const double Lowest = 100;

    /// <summary>
    /// In K. At the boiling temperature saturated air consists of water only, so the search stops a little below it.
    /// </summary>
    private const double DistanceFromBoiling = 0.1;

    /// <summary>
    /// In K. The wet-bulb temperature is not higher than that of the air. Only air with a little more water than it can
    /// keep as vapour may exceed this limit.
    /// </summary>
    private const double AllowedExcess = 1;

    /// <summary>
    /// In K. At 0 °C the surplus jumps by the heat of fusion of the water that the air takes up. The change of the heat of
    /// evaporation makes up for that within less than 2 K.
    /// </summary>
    private const double WidthOfDoubt = 4;

    private readonly double _saturatedEnthalpy;
    private readonly double _saturatedHumidityRatio;

    /// <param name="conditions">Pressure, and temperature of the water.</param>
    /// <exception cref="FluidPropertyException">There is no saturated air at these conditions.</exception>
    public WetBulb(Conditions conditions)
    {
        if (conditions.SaturatedWaterFraction >= 1)
        {
            throw new OutOfRangeException(
                $"No air of {conditions.Temperature} K and {conditions.Pressure} Pa can be saturated, because water boils.");
        }

        var saturated = new MoistAir(conditions, conditions.SaturatedWaterFraction);
        _saturatedEnthalpy = saturated.EnthalpyPerDryAir;
        _saturatedHumidityRatio = saturated.HumidityRatio;
        CondensedEnthalpy = conditions.CondensedEnthalpy;
    }

    /// <summary>Enthalpy of the water in J/kg.</summary>
    public double CondensedEnthalpy { get; }

    /// <summary>In J/kg. Dry air with this enthalpy has the temperature of the water as its wet-bulb temperature.</summary>
    public double EnthalpyOfDryAir => _saturatedEnthalpy - _saturatedHumidityRatio * CondensedEnthalpy;

    /// <summary>
    /// Enthalpy in J per kg of dry air that is left over when some air passes the water. It is positive if the water
    /// has to become warmer, and zero if it has the wet-bulb temperature of the air.
    /// </summary>
    public double SurplusOf(MoistAir air) => air.EnthalpyPerDryAir
        + (_saturatedHumidityRatio - air.HumidityRatio) * CondensedEnthalpy
        - _saturatedEnthalpy;

    /// <summary>Returns the wet-bulb temperature of humid air in K.</summary>
    /// <remarks>
    /// Around 0 °C there can be two: one for a bulb with ice and a higher one for liquid water, since it takes more
    /// heat to evaporate ice. Then <see cref="SearchAsInOriginal"/> decides.
    /// </remarks>
    /// <exception cref="SolutionNotFoundException">There is none in the range of the equations.</exception>
    public static double TemperatureOf(MoistAir air) => FindNearEstimate(air) ?? SearchAsInOriginal(air);

    /// <summary>
    /// Whether <see cref="TemperatureOf"/> would certainly return a temperature at which the surplus of the air is known to be
    /// zero. If it is false, the air can still have this wet-bulb temperature.
    /// </summary>
    /// <remarks>
    /// The surplus falls when the bulb becomes warmer, except for the jump at 0 °C. So there is one solution with ice at most,
    /// and one with liquid water. If one of them is known, the sign on the other side of the jump tells whether the
    /// other exists too. Further away than <see cref="WidthOfDoubt"/> it cannot.
    /// </remarks>
    public static bool IsCertainlyThatOf(MoistAir air, double temperature)
    {
        const double Melting = TriplePointTemperature;
        double highest = HighestFor(air);
        if (!(temperature >= Lowest && temperature <= highest))
        {
            return false;
        }

        if (Math.Abs(temperature - Melting) > WidthOfDoubt || highest <= Melting)
        {
            return true;
        }

        double SurplusAt(double bulb) => new WetBulb(air.Conditions.Equations.At(bulb, air.Pressure)).SurplusOf(air);
        return temperature > Melting
            ? SurplusAt(Melting) > LargestSurplus
            : SurplusAt(Math.BitIncrement(Melting)) < -LargestSurplus;
    }

    /// <summary>In K. The search looks no higher, unless it finds nothing.</summary>
    private static double HighestFor(MoistAir air) => Math.Min(
        air.Temperature + AllowedExcess,
        air.Conditions.Equations.CondensedWater.SaturationTemperatureAt(air.Pressure) - DistanceFromBoiling);

    /// <summary>Starts at the wet-bulb temperature of a simple model.</summary>
    /// <returns>The temperature in K, or null if a thorough search is necessary.</returns>
    internal static double? FindNearEstimate(MoistAir air)
    {
        HumidAirEquations equations = air.Conditions.Equations;
        double pressure = air.Pressure;
        if (pressure > HumidAirLimits.HighestPressure)
        {
            return null; // There the surplus does not fall steadily any more.
        }

        double enthalpy = ApproximateAir.EnthalpyPerDryAir(air.Temperature, air.HumidityRatio);

        double SurplusInModel(double temperature)
        {
            double saturated = ApproximateAir.HumidityRatio(equations.CondensedWater, temperature, pressure, 1);
            return enthalpy
                + (saturated - air.HumidityRatio) * ApproximateAir.CondensedEnthalpy(temperature)
                - ApproximateAir.EnthalpyPerDryAir(temperature, saturated);
        }

        try
        {
            double highest = Math.Min(air.Temperature + AllowedExcess,
                equations.CondensedWater.SaturationTemperatureAt(pressure) - WidthOfBoiling);
            double? found = EstimatedRoot.Of(SurplusInModel, Lowest, highest)?.Refine(
                temperature => new WetBulb(equations.At(temperature, pressure)).SurplusOf(air),
                Lowest,
                highest,
                CurvatureOfSaturation);
            return found is { } solution && IsCertainlyThatOf(air, solution) ? solution : null;
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }

    /// <summary>
    /// Searches the whole range, from the temperature of the air down. The search always goes the same way as in the original, so
    /// that both return the same one of two solutions.
    /// </summary>
    internal static double SearchAsInOriginal(MoistAir air)
    {
        HumidAirEquations equations = air.Conditions.Equations;
        double boiling = equations.CondensedWater.SaturationTemperatureAt(air.Pressure);
        double limit = Math.Min(air.Temperature, boiling) + AllowedExcess;

        var search = new RootSearch(
            temperature => new WetBulb(equations.At(temperature, air.Pressure)).SurplusOf(air),
            (_, surplus) => Math.Abs(surplus) <= LargestSurplus);
        return search.Between(Math.Min(limit, boiling - DistanceFromBoiling), Lowest)
            ?? search.Among(RootSearch.Spread(Math.Min(limit, boiling), Lowest))
            ?? throw new SolutionNotFoundException(
                $"Humid air of {air.Temperature} K and {air.Pressure} Pa with a water mole fraction of "
                + $"{air.WaterFraction} has no wet-bulb temperature.");
    }
}
