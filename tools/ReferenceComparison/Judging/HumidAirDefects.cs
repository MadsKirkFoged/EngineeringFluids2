using CoolPropSharp;

namespace ReferenceComparison.Judging;

/// <summary>Proven errors of the original in its model of humid air.</summary>
internal static class HumidAirDefects
{
    /// <summary>In Pa. Below it IAPWS-IF97 has no liquid water.</summary>
    private const double LowestPressureOfIndustrialWater = 611.213;

    /// <summary>
    /// Humid air follows Z = 1 + B rho + C rho2. A smaller Z than this needs B2 > 3 C. Then the pressure has a maximum,
    /// up to which Z is at least 1/3, so that the state lies behind this maximum and is no gas.
    /// </summary>
    private const double SmallestCompressibilityFactor = 0.25;

    /// <summary>In K. A dew point of the original with a larger error is wrong.</summary>
    private const double LargestErrorOfDewPoint = 0.01;

    private static readonly string[] s_withoutVolume = ["W", "psi_w", "R", "D", "B", "P_w", "M", "K"];

    /// <summary>
    /// Errors in properties that belong to a given temperature and humidity. The first that explains a difference
    /// counts.
    /// </summary>
    public static readonly DefectRule[] OfProperties =
    [
        new("06-BUG-2", "Pressures below 611.213 Pa are refused",
            e => e.OnlyWeAnswer && e.Inputs.AirPressure < LowestPressureOfIndustrialWater),
        new("06-BUG-10", "The volume is that of no gas",
            e => NeedsVolume(e) && HasNoGasVolume(e)),
        new("06-BUG-10", "The state has no heat capacity",
            e => NeedsVolume(e) && !e.Ours.IsValue && e.Ask("C") is null),
        new("06-BUG-10", "The search for the volume does not converge",
            e => NeedsVolume(e) && !e.Ours.IsValue && !HasSteadyVolume(e)),
        new("06-BUG-10", "The wet bulb is warmer than the air, because its enthalpy is that of no gas",
            e => e.OnlyOriginalAnswers && e.Question.Output == "B" && e.Original.Value > e.Inputs.ValueOf("T")
                && e.AskUs("H") is null),
        new("06-BUG-10", "The wet bulb is not found, because the enthalpy of moist or saturated air is that of no gas",
            e => e.OnlyWeAnswer && e.Question.Output == "B" && (HasNoGasVolume(e)
                || HasNoGasVolume(e, e.Inputs with { Value1 = e.Ours.Value, Name2 = "R", Value2 = 1 }))),
        new("06-BUG-3", "Cold compressed air has no entropy",
            e => e.OnlyWeAnswer && e.Question.Output is "S" or "Sha"),
        new("06-BUG-6", "The wet-bulb temperature is not found",
            e => e.OnlyWeAnswer && e.Question.Output == "B" && IsWetBulb(e, e.Ours.Value)),
        new("06-BUG-9", "Saturated air is refused, because rounding makes its relative humidity larger than 1",
            e => e.OnlyWeAnswer && e.Question.Output == "R" && e.Ours.Value == 1),
        new("03-17.5", "Water vapour below the triple point is saturated at another pressure than the given one",
            e => e.Question.Output is "M" or "K" && e.Original.IsValue && e.Ours.IsValue
                && HumidAirTolerance.Difference(e.Question.Output, e.Ours.Value, e.Original.Value)
                    <= EffectOfWrongVapourPressure(e)),
        new("06-BUG-4", "The dew point is not one",
            e => e.Question.Output == "D" && e.Original.IsValue && !IsDewPoint(e, e.Original.Value)
                && (!e.Ours.IsValue || IsDewPoint(e, e.Ours.Value))),
    ];

    public static readonly DefectRule EndlessSearch = new(
        "06-10.3", "The search for the humidity ratio of dry air never ends", e => e.OnlyWeAnswer);

    public static readonly DefectRule StateNotFound = new(
        "06-10.4", "Some states are not found although they exist", e => e.OnlyWeAnswer);

    public static readonly DefectRule InexactSearch = new(
        "06-10.4", "The state that was found does not have the given property", e => e.Original.IsValue);

    /// <summary>
    /// Air that holds more water than saturated air is no solution when there is ordinary air with the same property.
    /// </summary>
    public static readonly DefectRule Supersaturated = new(
        "06-10.4", "The air that was found is supersaturated, although ordinary air has the given property",
        e => e.Question.Output == "W" && IsPossible(e, e.Ours.Value) && !IsPossible(e, e.Original.Value));

    /// <summary>
    /// The search for a temperature starts at the dew point, which the original calculates again and gets wrong for
    /// very cold air. A solution below the wrong dew point is not found, but another one may be. The start also decides
    /// from which end of the range the search follows the slope.
    /// </summary>
    public static readonly DefectRule SearchFromWrongDewPoint = new(
        "06-BUG-4", "The search starts at a wrong dew point",
        e => e.Question.Output == "T" && e.Inputs.Name1 == "D" && e.For("D").AskAt(e.Inputs with
        {
            Name1 = "T",
            Value1 = e.Inputs.Value1,
            Name2 = "R",
            Value2 = 1,
        }) > Math.Min(e.Ours.Value, e.Inputs.Value1 + LargestErrorOfDewPoint));

    /// <summary>
    /// The search for a temperature starts with the ends of a range. At a high pressure the original has
    /// no volume at the cold end, or that of a liquid. This leads it to another solution.
    /// </summary>
    public static readonly DefectRule SearchFromNoGas = new(
        "06-BUG-10", "The search starts with a volume that is not that of a gas",
        e => e.Original.IsValue && e.Question.Output == "T" && IsNoGasAtColdEnd(e));

    /// <summary>
    /// The temperature of saturated or moist air is searched up to 1 K below the boiling point. Below the triple point
    /// the original gets this wrong: its own vapour pressure there is not the given one.
    /// </summary>
    public static readonly DefectRule SearchToWrongBoilingPoint = new(
        "03-17.5", "The search ends at a wrong boiling point, below the solution",
        e =>
        {
            const double DistanceFromBoiling = 1;
            const double LargestError = 1e-3;
            double pressure = e.Inputs.AirPressure!.Value;
            var water = new Question("Water", "T", new Inputs("P", pressure, "Q", 0));
            return e.Question.Output == "T" && e.Inputs.Name1 == "R"
                && e.OriginalLibrary.Ask(water).ValueOrNull is { } boiling
                && e.OriginalLibrary.Ask(water.For("P").At(new Inputs("T", boiling, "Q", 0))).ValueOrNull is { } found
                && Math.Abs(found / pressure - 1) > LargestError
                && e.Ours.Value > boiling - DistanceFromBoiling;
        });

    /// <summary>Reasons why the original returns another state that also has the given properties.</summary>
    public static readonly DefectRule[] OtherSolutions =
        [Supersaturated, SearchFromWrongDewPoint, SearchFromNoGas, SearchToWrongBoilingPoint];

    /// <summary>Whether the definition proves our value: that of a dew point, a wet bulb or saturated air.</summary>
    public static bool IsProvenByDefinition(Evidence e) => e.Question.Output switch
    {
        "B" => IsWetBulb(e, e.Ours.Value),
        "D" => IsDewPoint(e, e.Ours.Value),
        "R" => e.Ours.Value == 1,

        // The difference is as large as the error of the original makes it, see 03-17.5.
        "M" or "K" => e.Original.IsValue,
        _ => false,
    };

    /// <summary>
    /// Whether the given temperature allows so much water. A humidity ratio is found with an error of up to 1e-9.
    /// </summary>
    private static bool IsPossible(Evidence e, double humidityRatio) =>
        e.For("W").AskUsAt(e.Inputs with { Name2 = "R", Value2 = 1 }) is not { } saturated
        || humidityRatio <= saturated * (1 + 1e-6) + 1e-9;

    /// <summary>
    /// The largest relative change of viscosity and conductivity. Both are taken from saturated vapour of the total
    /// pressure, see 06-BUG-7. The original finds a state for this pressure whose own pressure is another one. The
    /// temperature follows from the Clausius-Clapeyron equation, dp / p = L dT / (R T2), and both properties are about
    /// proportional to it.
    /// </summary>
    private static double EffectOfWrongVapourPressure(Evidence e)
    {
        const double HeatOfEvaporation = 5e4;
        const double GasConstant = 8.314;
        const double Margin = 2;
        double pressure = e.Inputs.AirPressure!.Value;
        var vapour = new Question("Water", "T", new Inputs("P", pressure, "Q", 1));
        if (pressure > LowestPressureOfIndustrialWater
            || e.OriginalLibrary.Ask(vapour).ValueOrNull is not { } temperature
            || e.OriginalLibrary.Ask(vapour.For("Dmolar")).ValueOrNull is not { } density)
        {
            return 0;
        }

        var found = new Question("Water", "P", new Inputs("T", temperature, "Dmolar", density, "gas"));
        double error = Math.Abs(e.OriginalLibrary.Ask(found).Value / pressure - 1);
        return Margin * error * GasConstant * temperature / HeatOfEvaporation;
    }

    private static bool NeedsVolume(Evidence e) => !s_withoutVolume.Contains(e.Question.Output);

    private static bool HasNoGasVolume(Evidence e) => HasNoGasVolume(e, e.Inputs);

    private static bool HasNoGasVolume(Evidence e, Inputs state) =>
        e.For("Z").AskAt(state) is not { } z || z < SmallestCompressibilityFactor || IsBehindHighestPressure(e, state, z);

    /// <summary>
    /// Whether the pressure of the gas has a maximum at a smaller density than that of the original. The two virial
    /// coefficients follow from two volumes of the original, one of them at a low pressure where it finds the gas.
    /// </summary>
    private static bool IsBehindHighestPressure(Evidence e, Inputs state, double z)
    {
        const double LowPressure = 0.1;
        const double RoundingError = 1e-4;
        if (e.For("W").AskAt(state) is not { } humidityRatio)
        {
            return false;
        }

        double pressure = state.AirPressure!.Value;
        Inputs thinner = state with { Name2 = "W", Value2 = humidityRatio, AirPressure = LowPressure * pressure };
        if (e.For("Z").AskAt(thinner) is not { } thinZ)
        {
            return false;
        }

        // In units of the density of an ideal gas at the given pressure.
        (double density, double thinDensity) = (1 / z, LowPressure / thinZ);
        (double slope, double thinSlope) = ((z - 1) / density, (thinZ - 1) / thinDensity);
        double c = (slope - thinSlope) / (density - thinDensity);
        double b = slope - c * density;
        double inverseOfDensest = -b + Math.Sqrt(b * b - 3 * c);
        return inverseOfDensest > 0 && density * inverseOfDensest > 1 + RoundingError;
    }

    private static bool IsNoGasAtColdEnd(Evidence e)
    {
        // The range in which the original searches, see section 10.3 of docs/behaviour/06-humid-air.md.
        const double LowestTemperature = 130;
        const double LowestTemperatureOfDryAir = 135;
        const double AlmostDry = 1e-10;
        Inputs given = e.Inputs;
        double coldest = given.Name1 switch
        {
            "D" => given.Value1,
            "W" when given.Value1 < AlmostDry => LowestTemperatureOfDryAir,
            "W" => e.For("D").AskUsAt(given with { Name1 = "T", Value1 = e.Ours.Value, Name2 = "W", Value2 = given.Value1 })
                ?? LowestTemperature,
            _ => LowestTemperature,
        };
        Inputs coldEnd = given with { Name1 = "T", Value1 = coldest, Name2 = given.Name1, Value2 = given.Value1 };

        // Two gases of the same state have nearly the same volume.
        const double SameGas = 1e-2;
        return !(Math.Abs(e.For("Z").AskAt(coldEnd) / e.For("Z").AskUsAt(coldEnd) - 1 ?? 1) <= SameGas);
    }

    /// <summary>
    /// Whether the volume of the original falls when the pressure rises a little. Where the equation has no solution,
    /// the original returns the last of 99 attempts, which changes at random.
    /// </summary>
    private static bool HasSteadyVolume(Evidence e)
    {
        const double Step = 1e-4;
        double[] volumes = [.. Enumerable.Range(-2, 5)
            .Select(i => e.Inputs with { AirPressure = e.Inputs.AirPressure * (1 + i * Step) })
            .Select(neighbour => e.For("Vha").AskAt(neighbour) ?? double.NaN)];
        return volumes.Zip(volumes.Skip(1)).All(pair => pair.First > pair.Second);
    }

    /// <summary>
    /// Whether air that takes up water until it is saturated at this temperature keeps its enthalpy, apart from that of
    /// the water. The values are those of the original where it has them.
    /// </summary>
    private static bool IsWetBulb(Evidence e, double temperature)
    {
        const double AllowedInJoulePerKilogram = 0.1;
        const double IceMelts = 273.16;
        double? Get(string output, Inputs inputs) =>
            e.For(output).AskAt(inputs) ?? e.OurLibrary.Ask(e.Question.For(output).At(inputs)).ValueOrNull;

        double pressure = e.Inputs.AirPressure!.Value;
        Inputs saturated = e.Inputs with { Value1 = temperature, Name2 = "R", Value2 = 1 };
        var water = new Question("Water", "Hmass", new Inputs("T", temperature, "P", pressure));
        double? enthalpyOfWater = temperature > IceMelts
            ? e.OurLibrary.Ask(water).ValueOrNull
            : IceState.At(temperature, pressure).MassEnthalpy;
        double? enthalpy = Get("H", saturated);
        double? surplus = Get("H", e.Inputs)
            + (Get("W", saturated) - Get("W", e.Inputs)) * enthalpyOfWater
            - enthalpy;
        return Math.Abs(surplus ?? double.NaN) <= AllowedInJoulePerKilogram + 1e-6 * Math.Abs(enthalpy ?? 0);
    }

    /// <summary>At the dew point, saturated air holds as much water as the air in question.</summary>
    private static bool IsDewPoint(Evidence e, double temperature)
    {
        double? held = e.For("psi_w").AskAt(e.Inputs with { Value1 = temperature, Name2 = "R", Value2 = 1 });
        return Math.Abs(held / e.Ask("psi_w") - 1 ?? double.NaN) < 1e-5;
    }
}
