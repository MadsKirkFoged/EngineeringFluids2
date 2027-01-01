using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// Humid air at states all over the range. For each state it asks for all properties, from temperature, pressure and
/// humidity, and then for the state itself, from every pair of properties that can be solved. A few states are also
/// given with other measures of the humidity, asked for other properties after a search, and calculated without checks
/// of the range.
/// </summary>
internal static class HumidAirSuite
{
    private const int StatesPerRound = 100;

    /// <summary>
    /// Searches with a wet-bulb temperature take the original up to a second. So only some states ask for one.
    /// </summary>
    private const int StatesPerWetBulbSearch = 5;

    /// <summary>Only some states ask in more ways than the usual ones.</summary>
    private const int StatesPerRareQuestion = 5;

    private static readonly string[] s_outputs =
    [
        "W", "psi_w", "R", "D", "B", "P_w", "V", "Vha", "H", "Hha", "U", "Uha", "S", "Sha", "C", "Cha", "CV", "CVha",
        "M", "K", "Z", "speed_of_sound", "isentropic_exponent",
    ];

    /// <summary>Inputs from which, together with any other property, the state can be found.</summary>
    private static readonly string[] s_mainInputs = ["T", "W", "R", "D"];

    private static readonly string[] s_waterContent = ["W", "psi_w", "P_w", "D"];

    /// <summary>
    /// Supplies the properties to search from. The original has none at low pressures, see 06-BUG-2, and wrong ones for
    /// cold dense air, see 06-BUG-10. Both libraries still get the same inputs.
    /// </summary>
    private static readonly SharpLibrary s_startingValues = new();

    public static IEnumerable<Case> Cases(SuiteContext context) =>
        StatesOfTheRange(context).Concat(WithoutLimits(context));

    private static IEnumerable<Case> StatesOfTheRange(SuiteContext context)
    {
        int count = 0;
        foreach (Inputs state in States(context).Take(StatesPerRound * context.Rounds))
        {
            foreach (string output in s_outputs.Where(output => !state.Has(output)))
            {
                yield return context.Case($"from T and {state.Name2}", output, state);
            }

            foreach (Case search in Searches(context, state, withWetBulb: count % StatesPerWetBulbSearch == 0))
            {
                yield return search;
            }

            if (count % StatesPerRareQuestion == 1)
            {
                IEnumerable<Case> rareQuestions =
                    [.. OtherMeasuresOfHumidity(context, state), .. PropertiesOfFoundState(context, state)];
                foreach (Case rare in rareQuestions)
                {
                    yield return rare;
                }
            }

            count++;
        }
    }

    /// <summary>
    /// Half of the states are those of weather and air conditioning, the other half fill the whole range.
    /// </summary>
    private static IEnumerable<Inputs> States(SuiteContext context)
    {
        static double Between(double lowest, double highest, double part) => lowest + (highest - lowest) * part;
        static double BetweenLogarithms(double lowest, double highest, double part) =>
            lowest * Math.Pow(highest / lowest, part);

        EvenSpread conditions = context.SpreadFor("conditions");
        EvenSpread humidities = context.SpreadFor("humidities");
        while (true)
        {
            (double t, double p) = conditions.Next();
            (double kind, double amount) = humidities.Next();
            (double temperature, double pressure) = kind * 100 % 2 < 1
                ? (Between(230, 380, t), BetweenLogarithms(5e4, 2.5e5, p))
                : (BetweenLogarithms(130, 623, t), BetweenLogarithms(10, 1e7, p));
            (string name, double humidity) = kind switch
            {
                < 0.1 => ("R", 0),
                < 0.25 => ("R", 1),
                < 0.4 => ("R", BetweenLogarithms(1e-6, 1, amount)),
                < 0.8 => ("R", amount),
                _ => ("W", BetweenLogarithms(1e-8, 10, amount)),
            };
            yield return new Inputs("T", temperature, name, humidity) { AirPressure = pressure };
        }
    }

    /// <summary>All properties, with the humidity as mole fraction and as partial pressure.</summary>
    private static IEnumerable<Case> OtherMeasuresOfHumidity(SuiteContext context, Inputs state) =>
        from measure in new[] { "psi_w", "P_w" }
        let value = KnownValue(context, state, measure)
        where value is not null
        from output in s_outputs
        where output != measure
        select context.Case(
            $"from T and {measure}", output, state with { Name2 = measure, Value2 = value.Value });

    /// <summary>Not the unknown temperature or humidity itself, but what follows from it.</summary>
    private static IEnumerable<Case> PropertiesOfFoundState(SuiteContext context, Inputs state) =>
        from pair in new[] { ("W", "H"), ("R", "V"), ("D", "H"), ("T", "V") }
        where IsOrdinaryGas(context, state)
        let main = KnownValue(context, state, pair.Item1)
        let other = KnownValue(context, state, pair.Item2)
        where main is not null && other is not null
        let given = state with { Name1 = pair.Item1, Value1 = main.Value, Name2 = pair.Item2, Value2 = other.Value }
        from output in new[] { "H", "S", "V", "R", "C", "M", "D" }
        where !given.Has(output)
        select context.Case($"property from {pair.Item1} and {pair.Item2}", output, given);

    /// <summary>
    /// Without checks of the range both libraries also calculate air that is hotter than the model allows, and
    /// supersaturated air.
    /// </summary>
    private static IEnumerable<Case> WithoutLimits(SuiteContext context)
    {
        const int StatesWithoutLimitsPerRound = 10;
        using IDisposable restoration = Setting.Switch(Setting.NoLimitChecks);
        EvenSpread conditions = context.SpreadFor("without limits");
        for (int i = 0; i < StatesWithoutLimitsPerRound * context.Rounds; i++)
        {
            (double u, double v) = conditions.Next();
            Inputs state = i % 2 == 0
                ? new Inputs("T", 624 + 200 * u, "W", 0.5 * v) { AirPressure = 101_325 }
                : new Inputs("T", 250 + 100 * u, "R", 1 + 0.5 * v) { AirPressure = 101_325 };
            foreach (string output in s_outputs.Where(output => !state.Has(output)))
            {
                yield return context.Case("without limits", output, state);
            }
        }
    }

    /// <summary>A property of a state, as an input for both libraries.</summary>
    private static double? KnownValue(SuiteContext context, Inputs state, string name) => state.Has(name)
        ? state.ValueOf(name)
        : s_startingValues.Ask(new Question(context.Fluid.Name, name, state)).ValueOrNull;

    /// <summary>Supersaturated air is not searched, and neither is a state that is no gas.</summary>
    private static bool IsOrdinaryGas(SuiteContext context, Inputs state) =>
        KnownValue(context, state, "R") is not null && KnownValue(context, state, "V") is not null;

    private static IEnumerable<Case> Searches(SuiteContext context, Inputs state, bool withWetBulb)
    {
        double? Known(string name) => KnownValue(context, state, name);
        if (!IsOrdinaryGas(context, state))
        {
            yield break;
        }

        foreach (string main in s_mainInputs)
        {
            foreach (string other in s_outputs.Where(other => IsSolvable(main, other) && (other != "B" || withWetBulb)))
            {
                if (Known(main) is { } mainValue && Known(other) is { } otherValue)
                {
                    yield return context.Case(
                        $"from {main} and {other}", main == "T" ? "W" : "T", state with
                        {
                            Name1 = main,
                            Value1 = mainValue,
                            Name2 = other,
                            Value2 = otherValue,
                        });
                }
            }
        }
    }

    /// <summary>
    /// The original does not solve all pairs with the mole fraction or the partial pressure of water, see section 3 of
    /// docs/DIFFERENCES.md. The unit tests cover them.
    /// </summary>
    private static bool IsSolvable(string main, string other) => main switch
    {
        "T" => other is not ("W" or "R" or "D" or "psi_w" or "P_w"),
        "R" => other != "R",
        _ => !s_waterContent.Contains(other),
    };
}
