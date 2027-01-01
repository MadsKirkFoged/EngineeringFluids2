using CoolPropSharp.Numerics;
using static CoolPropSharp.HumidAir.HumidAirConstants;
using static CoolPropSharp.HumidAirProperty;

namespace CoolPropSharp.HumidAir;

/// <summary>
/// Finds humid air of a known enthalpy or wet-bulb temperature with a few evaluations, wherever it is certain that there is no
/// other solution. Everything else is left to <see cref="StateFinder"/>.
/// </summary>
/// <param name="equations">The model.</param>
/// <param name="pressure">Total pressure in Pa.</param>
/// <remarks>
/// <para>
/// At a constant water content or relative humidity, the enthalpy per kilogram of dry air rises with the temperature. At a
/// constant temperature it rises with the water content, as long as the air is not supersaturated. This was found on a dense net
/// over the whole range of the model. Between the limits below there is therefore a single solution at most, and it does not
/// matter from where a search comes.
/// </para>
/// <para>The methods return null when they do not find it, or when it is not certain to be the only one.</para>
/// </remarks>
internal sealed class QuickStateFinder(HumidAirEquations equations, double pressure)
{
    /// <summary>In K. In colder dry air of high pressure the equations have gaps.</summary>
    private const double LowestTemperature = 135;

    private const double HighestTemperature = HumidAirLimits.HighestTemperature;

    /// <summary>In kg/kg. With less water its effect is too small to find its amount.</summary>
    private const double LowestHumidityRatio = 1e-9;

    private const double LowestRelativeHumidity = 1e-9;

    /// <summary>Whether a property is one of those that can be searched here.</summary>
    public static bool CanFind(HumidAirProperty property) => property is EnthalpyPerDryAir or WetBulbTemperature;

    /// <summary>Finds the water content of air with a known temperature.</summary>
    /// <param name="conditions">The temperature and the pressure.</param>
    /// <param name="wanted">Enthalpy or wet-bulb temperature.</param>
    public MoistAir? AtTemperature(Conditions conditions, KnownValue wanted) => OrNull(() =>
    {
        double temperature = conditions.Temperature;
        if (temperature is < LowestTemperature or > HighestTemperature)
        {
            return null;
        }

        EnthalpyBalance balance = BalanceFor(wanted);
        double slope = ApproximateAir.EnthalpyOfVapour(temperature) - balance.CondensedEnthalpy;
        double start = (balance.EnthalpyOfDryAir - ApproximateAir.EnthalpyPerDryAir(temperature, 0)) / slope;

        // Only the mixture changes, which takes little time. The search can go on until nothing changes any more.
        const double FirstStep = 1e-3;
        MoistAir AirWith(double humidityRatio) => new(conditions, WaterMoleFractionOf(humidityRatio));
        RootResult humidity = RootNearGuess.Secant(
            x => balance.SurplusOf(AirWith(x)),
            Math.Max(start, LowestHumidityRatio),
            FirstStep * Math.Max(start, LowestHumidityRatio),
            lowest: LowestHumidityRatio,
            highest: HumidAirLimits.HighestHumidityRatio);
        return humidity.Found ? IfCertain(AirWith(humidity.Root), wanted) : null;
    });

    /// <summary>Finds the temperature of air with a known water content.</summary>
    /// <param name="waterFraction">Returns the mole fraction of water.</param>
    /// <param name="wanted">Enthalpy or wet-bulb temperature.</param>
    public MoistAir? WithWater(Func<double> waterFraction, KnownValue wanted) => OrNull(() =>
    {
        double fraction = waterFraction();
        double humidityRatio = HumidityRatioOf(fraction);
        EnthalpyBalance balance = BalanceFor(wanted);
        double SurplusInModel(double temperature) => balance.SurplusOf(
            ApproximateAir.EnthalpyPerDryAir(temperature, humidityRatio), humidityRatio);

        // The simple model is a straight line, so its slope anywhere leads to its root.
        EstimatedRoot line = EstimatedRoot.At(SurplusInModel, TriplePointTemperature);
        EstimatedRoot estimate = line with
        {
            Temperature = TriplePointTemperature - SurplusInModel(TriplePointTemperature) / line.Slope,
        };

        MoistAir AirOf(double temperature) => new(equations.At(temperature, pressure), fraction);
        double? found = estimate.Refine(
            x => balance.SurplusOf(AirOf(x)), LowestTemperature, HighestTemperature, CurvatureOfSaturation);
        return found is { } solution ? IfCertain(AirOf(solution), wanted) : null;
    });

    /// <summary>Finds the temperature of air with a known relative humidity.</summary>
    /// <param name="relativeHumidity">From 0 to 1.</param>
    /// <param name="wanted">Enthalpy or wet-bulb temperature.</param>
    public MoistAir? WithRelativeHumidity(double relativeHumidity, KnownValue wanted) => OrNull(() =>
    {
        if (relativeHumidity is < LowestRelativeHumidity or > 1)
        {
            return null;
        }

        CondensedWater water = equations.CondensedWater;
        EnthalpyBalance balance = BalanceFor(wanted);
        double SurplusInModel(double temperature)
        {
            double humidityRatio = ApproximateAir.HumidityRatio(water, temperature, pressure, relativeHumidity);
            return balance.SurplusOf(ApproximateAir.EnthalpyPerDryAir(temperature, humidityRatio), humidityRatio);
        }

        MoistAir AirOf(double temperature)
        {
            Conditions conditions = equations.At(temperature, pressure);
            return new MoistAir(conditions, relativeHumidity * conditions.SaturatedWaterFraction);
        }

        double highest = Math.Min(water.SaturationTemperatureAt(pressure) - WidthOfBoiling, HighestTemperature);
        double? found = EstimatedRoot.Of(SurplusInModel, LowestTemperature, highest)?.Refine(
            x => balance.SurplusOf(AirOf(x)), LowestTemperature, highest, CurvatureOfSaturation);
        return found is { } solution && DewPoint.IsBesideStep(solution, pressure)
            ? IfCertain(AirOf(solution), wanted)
            : null;
    });

    /// <summary>
    /// The condition that both enthalpy and wet bulb come down to: the enthalpy of the air, less that of its water in the condensed
    /// state, is the enthalpy of dry air.
    /// </summary>
    /// <param name="CondensedEnthalpy">In J/kg. It is zero if the enthalpy itself is wanted.</param>
    /// <param name="EnthalpyOfDryAir">In J/kg.</param>
    private readonly record struct EnthalpyBalance(double CondensedEnthalpy, double EnthalpyOfDryAir)
    {
        public double SurplusOf(MoistAir air) => SurplusOf(air.EnthalpyPerDryAir, air.HumidityRatio);

        public double SurplusOf(double enthalpyPerDryAir, double humidityRatio) =>
            enthalpyPerDryAir - humidityRatio * CondensedEnthalpy - EnthalpyOfDryAir;
    }

    private EnthalpyBalance BalanceFor(KnownValue wanted)
    {
        if (wanted.Property == EnthalpyPerDryAir)
        {
            return new EnthalpyBalance(0, wanted.Value);
        }

        var bulb = new WetBulb(equations.At(wanted.Value, pressure));
        return new EnthalpyBalance(bulb.CondensedEnthalpy, bulb.EnthalpyOfDryAir);
    }

    /// <summary>Returns the air unless a thorough search could prefer another one.</summary>
    private MoistAir? IfCertain(MoistAir air, KnownValue wanted)
    {
        bool isCertain = air.WaterFraction <= HumidAirLimits.HighestWaterFraction
            && IsUnsaturated(air)
            && (wanted.Property != WetBulbTemperature || WetBulb.IsCertainlyThatOf(air, wanted.Value));
        return isCertain ? air : null;
    }

    /// <summary>
    /// Saturated air holds at least as much water as follows from the vapour pressure. So the expensive exact comparison is only
    /// necessary for nearly saturated air.
    /// </summary>
    private bool IsUnsaturated(MoistAir air) =>
        air.WaterFraction * pressure <= equations.CondensedWater.SaturationPressureAt(air.Temperature)
        || (DewPoint.IsBesideStep(air.Temperature, pressure) && !air.IsSupersaturated);

    /// <summary>Returns null also above the pressures for which it is certain that there is one solution at most.</summary>
    private MoistAir? OrNull(Func<MoistAir?> search)
    {
        if (pressure > HumidAirLimits.HighestPressure)
        {
            return null;
        }

        try
        {
            return search();
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }
}
