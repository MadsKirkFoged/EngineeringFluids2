using CoolPropSharp.Numerics;
using static CoolPropSharp.HumidAirProperty;

namespace CoolPropSharp.HumidAir;

/// <summary>One known property and its value in SI units.</summary>
internal readonly record struct KnownValue(HumidAirProperty Property, double Value)
{
    /// <summary>
    /// Whether the value tells how much water the air holds, without knowledge of the dry-bulb temperature.
    /// </summary>
    public bool IsWaterContent => Property
        is HumidityRatio
        or WaterMoleFraction
        or WaterPartialPressure
        or DewPointTemperature;
}

/// <summary>Finds the temperature and the amount of water of humid air from two known properties.</summary>
/// <param name="equations">The model.</param>
/// <param name="pressure">Total pressure in Pa.</param>
/// <remarks>
/// A state needs two numbers: its temperature and its water content. If one of them is known, the other one follows
/// directly or from a search in one dimension. The same holds for the relative humidity, which gives the water content
/// for each temperature. Two other properties, such as enthalpy and entropy, are refused.
/// <para>
/// Often several temperatures fit. The one that the original finds is returned, so the search for a temperature
/// goes the same way (<see cref="SearchAsInOriginal"/>). Only if that fails, all others are looked for
/// (<see cref="SearchEverywhere"/>). Where it is certain that there is only one, <see cref="QuickStateFinder"/> finds it first.
/// </para>
/// </remarks>
internal sealed class StateFinder(HumidAirEquations equations, double pressure)
{
    /// <summary>
    /// A solution must have the wanted value within this fraction of it. The searches are much more exact; a larger
    /// difference means that the property jumps past the wanted value.
    /// </summary>
    private const double AllowedError = 1e-7;

    /// <summary>A smaller difference than this fraction of a value is a rounding error.</summary>
    private const double RoundingError = 1e-14;

    /// <summary>The same as <see cref="AllowedError"/> for wet-bulb temperatures, in K.</summary>
    private const double AllowedErrorOfWetBulb = 1e-4;

    /// <summary>
    /// In K. The search goes this far beyond the dew point, so that rounding errors do not exclude saturated air.
    /// </summary>
    private const double MarginOfSaturation = 1e-6;

    /// <summary>
    /// The amount of water per amount of dry air, or the relative humidity, below which the original searches air as if it
    /// were dry.
    /// </summary>
    private const double AlmostDry = 1e-10;

    // In K. The original searches the temperature of dry air between these limits. They differ from those of the model, but
    // no solution is taken from outside of the model.
    private const double LowestOfDryAir = 135;
    private const double HighestOfDryAir = 1000;
    private const double HighestOfDryAirFromRelativeHumidity = 640;

    /// <summary>
    /// In K. With a known relative humidity the original searches up to this distance from the boiling temperature.
    /// </summary>
    private const double DistanceFromBoiling = 1;

    /// <summary>
    /// The humidity ratios among which the wanted one is searched. Cold air holds very little water, so the steps are
    /// equal factors.
    /// </summary>
    private static readonly double[] s_humidityRatios =
        [0, .. Enumerable.Range(-65, 70).Select(i => Math.Pow(10, i / 5.0)), HumidAirLimits.HighestHumidityRatio];

    private readonly QuickStateFinder _quick = new(equations, pressure);

    /// <exception cref="UnsupportedInputException">The two properties do not define a state.</exception>
    /// <exception cref="OutOfRangeException">A value lies outside of the range of the equations.</exception>
    /// <exception cref="SolutionNotFoundException">There is no such humid air.</exception>
    public MoistAir Find(KnownValue first, KnownValue second) => (first, second) switch
    {
        ({ Property: DryBulbTemperature }, _) => FindWaterContent(first.Value, second),
        (_, { Property: DryBulbTemperature }) => FindWaterContent(second.Value, first),

        ({ IsWaterContent: true }, { IsWaterContent: true }) => throw new UnsupportedInputException(
            $"{first.Property} and {second.Property} both tell how much water the air holds. Give one of them "
            + $"together with a property that depends on the temperature."),
        ({ IsWaterContent: true, Value: 0 }, { Property: RelativeHumidity, Value: 0 })
            or ({ Property: RelativeHumidity, Value: 0 }, { IsWaterContent: true, Value: 0 }) => throw new UnsupportedInputException(
            $"{first.Property} = 0 and {second.Property} = 0 both say that the air is dry. This is possible at every temperature. "
            + $"Give one of them together with a property that depends on the temperature."),
        ({ IsWaterContent: true }, _) => FindTemperature(first, second),
        (_, { IsWaterContent: true }) => FindTemperature(second, first),

        ({ Property: RelativeHumidity }, _) => FindTemperature(first, second),
        (_, { Property: RelativeHumidity }) => FindTemperature(second, first),

        _ => throw new UnsupportedInputException(
            $"The state of humid air cannot be calculated from {first.Property} and {second.Property}. One of the two "
            + $"must be the dry-bulb temperature, the relative humidity or a measure of the water content."),
    };

    // ---- The temperature is known. ----

    private MoistAir FindWaterContent(double temperature, KnownValue other)
    {
        Conditions conditions = equations.At(temperature, pressure);
        if (other.IsWaterContent || other.Property == RelativeHumidity)
        {
            return new MoistAir(conditions, WaterFractionIn(conditions, other));
        }

        if (QuickStateFinder.CanFind(other.Property) && _quick.AtTemperature(conditions, other) is { } found)
        {
            return found;
        }

        MoistAir AirWith(double humidityRatio) =>
            new(conditions, HumidAirConstants.WaterMoleFractionOf(humidityRatio));

        RootSearch search = SearchFor(other, AirWith, isAllowed: _ => true);

        // Most properties change steadily with the water content. If there are two solutions, the drier air is taken. A
        // value that was rounded may lie a little beyond that of dry air.
        const double Dry = 0;
        double solution = search.Among(s_humidityRatios)
            ?? search.At(Dry)
            ?? throw NotFound(new KnownValue(DryBulbTemperature, temperature), other);
        return AirWith(solution);
    }

    // ---- The temperature is wanted. ----

    /// <param name="water">Water content or relative humidity.</param>
    /// <param name="other">Any other property.</param>
    private MoistAir FindTemperature(KnownValue water, KnownValue other)
    {
        if (QuickStateFinder.CanFind(other.Property) && FindTemperatureQuickly(water, other) is { } found)
        {
            return found;
        }

        MoistAir AirOf(double temperature)
        {
            Conditions conditions = equations.At(temperature, pressure);
            double fraction = WaterFractionIn(conditions, water);
            return fraction < 1
                ? new MoistAir(conditions, fraction)
                : throw new OutOfRangeException($"There is no air left at {temperature} K.");
        }

        bool IsAllowed(double temperature) =>
            temperature is >= HumidAirLimits.LowestTemperature and <= HumidAirLimits.HighestTemperature
            && AirOf(temperature).WaterFraction <= HumidAirLimits.HighestWaterFraction;

        RootSearch search = SearchFor(other, AirOf, IsAllowed);
        SearchRange range = TemperaturesFor(water);
        double solution = SearchAsInOriginal(search, range)
            ?? SearchEverywhere(search, range)
            ?? throw NotFound(water, other);
        return AirOf(solution);
    }

    private MoistAir? FindTemperatureQuickly(KnownValue water, KnownValue other) => water.Property == RelativeHumidity
        ? _quick.WithRelativeHumidity(water.Value, other)
        : _quick.WithWater(() => ContentIn(water), other);

    /// <summary>
    /// Searches as the original does: first between the ends of the range, and if that fails, along the slope from the
    /// end that is closer to the wanted value.
    /// </summary>
    /// <remarks>
    /// If several temperatures fit, this order decides which one is returned. So do the numbers: the first step of 1 %
    /// along the slope, and the steps of 5 % by which <see cref="RootSearch.Between"/> leaves an end where there is no
    /// gas. The slope may lead out of the range, to air that is colder than its dew point.
    /// </remarks>
    private static double? SearchAsInOriginal(RootSearch search, SearchRange range)
    {
        if (search.Between(range.Lowest, range.Highest) is { } solution)
        {
            return solution;
        }

        const double FirstStep = 0.01;
        (double start, bool isLowest) = search.CloserEnd(range.Lowest, range.Highest);
        return search.From(start, isLowest ? FirstStep * range.Lowest : -FirstStep * range.Highest);
    }

    /// <summary>Goes through the whole range in small steps, and then to the limits of what is possible.</summary>
    /// <remarks>
    /// Some properties, such as the viscosity of saturated air, rise and fall again. Then there are two solutions between
    /// the ends of the range, or there is one outside of it.
    /// </remarks>
    private static double? SearchEverywhere(RootSearch search, SearchRange range)
    {
        (double lowest, double highest) = (range.Lowest, range.Highest);
        (_, bool upwards) = search.CloserEnd(lowest, highest);

        return search.Among(upwards ? RootSearch.Spread(lowest, highest) : RootSearch.Spread(highest, lowest))
            ?? search.Among(RootSearch.Spread(lowest, range.LowestWithMargin))
            ?? search.Among(RootSearch.Spread(highest, HumidAirLimits.HighestTemperature));
    }

    /// <summary>Returns the temperatures between which humid air with a given amount of water usually is.</summary>
    /// <remarks>
    /// <para>
    /// With a known water content, that is from the dew point up, because colder air would be supersaturated. With a known
    /// relative humidity, it is up to the temperature of boiling water.
    /// </para>
    /// <para>
    /// The ranges are those of the original, because they have an influence on which one of several solutions is found.
    /// They are the usual range and not a limit: <see cref="SearchAsInOriginal"/> may return supersaturated air.
    /// </para>
    /// </remarks>
    private SearchRange TemperaturesFor(KnownValue water)
    {
        const double Lowest = HumidAirLimits.LowestTemperature;
        const double Highest = HumidAirLimits.HighestTemperature;

        switch (water.Property)
        {
            case RelativeHumidity when water.Value < AlmostDry:
                return new SearchRange(Lowest, HighestOfDryAirFromRelativeHumidity, Lowest);
            case RelativeHumidity:
                double boiling = equations.CondensedWater.BoilingTemperatureAt(pressure);
                return new SearchRange(Lowest, Math.Min(boiling - DistanceFromBoiling, Highest), Lowest);
            case DewPointTemperature:
                return FromSaturation(water.Value);
            default:
                double fraction = ContentIn(water);
                double saturation = DewPoint.TryFind(equations, pressure, fraction) ?? Lowest;
                return HumidAirConstants.HumidityRatioOf(fraction) < AlmostDry
                    ? new SearchRange(LowestOfDryAir, HighestOfDryAir, saturation - MarginOfSaturation)
                    : FromSaturation(saturation);
        }

        static SearchRange FromSaturation(double dewPoint) => new(dewPoint, Highest, dewPoint - MarginOfSaturation);
    }

    // ---- Both. ----

    /// <param name="wanted">The property that the air must have.</param>
    /// <param name="airOf">Returns the air for a value of the unknown.</param>
    /// <param name="isAllowed">Whether a value of the unknown lies within the range of the model.</param>
    private RootSearch SearchFor(KnownValue wanted, Func<double, MoistAir> airOf, Func<double, bool> isAllowed)
    {
        if (wanted.Property == WetBulbTemperature)
        {
            // The amount of heat is a simple function of the state. The wet-bulb temperature itself takes a search.
            var bulb = new WetBulb(equations.At(wanted.Value, pressure));
            return new RootSearch(
                x => WithoutRounding(bulb.SurplusOf(airOf(x)), WetBulb.RoundingErrorOfSurplus),
                (x, _) => isAllowed(x)
                    && Math.Abs(WetBulb.TemperatureOf(airOf(x)) - wanted.Value) <= AllowedErrorOfWetBulb);
        }

        double size = Math.Abs(wanted.Value) + SizeOf(wanted.Property);
        return new RootSearch(
            x => WithoutRounding(airOf(x)[wanted.Property] - wanted.Value, RoundingError * size),
            (x, difference) => isAllowed(x) && Math.Abs(difference) <= AllowedError * size);
    }

    /// <summary>
    /// Air without any water is a common solution and the end of a search. A rounding error must not hide it.
    /// </summary>
    private static double WithoutRounding(double difference, double roundingError) =>
        Math.Abs(difference) <= roundingError ? 0 : difference;

    /// <summary>A typical difference of a property whose value depends on the choice of its zero.</summary>
    private static double SizeOf(HumidAirProperty property) => property switch
    {
        EnthalpyPerDryAir or EnthalpyPerHumidAir or InternalEnergyPerDryAir or InternalEnergyPerHumidAir => 1e5,
        EntropyPerDryAir or EntropyPerHumidAir => 1e3,
        _ => 0,
    };

    private double WaterFractionIn(Conditions conditions, KnownValue water) => water.Property == RelativeHumidity
        ? water.Value * conditions.SaturatedWaterFraction
        : ContentIn(water);

    /// <summary>The mole fraction of water that belongs to a measure of the water content.</summary>
    private double ContentIn(KnownValue water) => water.Property switch
    {
        HumidityRatio => HumidAirConstants.WaterMoleFractionOf(water.Value),
        WaterMoleFraction => water.Value,
        WaterPartialPressure => water.Value / pressure,
        DewPointTemperature => equations.At(water.Value, pressure).SaturatedWaterFraction,
        _ => throw new ArgumentException($"{water.Property} is no measure of the water content.", nameof(water)),
    };

    private SolutionNotFoundException NotFound(KnownValue first, KnownValue second) => new(
        InvariantText.Of($"There is no humid air of {pressure} Pa with {first.Property} = {first.Value} and "
            + $"{second.Property} = {second.Value} in the range of the equations.")
        + (second.Property == WetBulbTemperature ? ReasonForNoWetBulb(first, second.Value) : ""));

    private static string ReasonForNoWetBulb(KnownValue other, double wetBulb)
    {
        const double WidthOfGap = 2; // Roughly, in K. The width depends on pressure and humidity.
        return other.Property == DryBulbTemperature && wetBulb > other.Value
            ? InvariantText.Of($" A wet bulb is never warmer than the air, but {wetBulb} K is more than {other.Value} K.")
            : Math.Abs(wetBulb - HumidAirConstants.TriplePointTemperature) < WidthOfGap
                ? InvariantText.Of($" At {HumidAirConstants.TriplePointTemperature} K the ice on a wet bulb melts. Its temperature "
                    + $"jumps there, because ice takes more heat to evaporate than liquid water, and some values are left out.")
                : "";
    }

    /// <summary>Where a temperature is usually found.</summary>
    /// <param name="Lowest">In K.</param>
    /// <param name="Highest">In K.</param>
    /// <param name="LowestWithMargin">
    /// In K. When <paramref name="Lowest"/> is the dew point, this is a little less, so that saturated air is found in
    /// spite of rounding errors.
    /// </param>
    private readonly record struct SearchRange(double Lowest, double Highest, double LowestWithMargin);
}
