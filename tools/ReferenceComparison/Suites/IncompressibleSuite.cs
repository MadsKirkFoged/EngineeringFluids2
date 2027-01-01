using System.Globalization;
using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// Everything about incompressible liquids: limits, properties, all input pairs, derivatives and the ways to write a
/// concentration.
/// </summary>
internal static class IncompressibleSuite
{
    /// <summary>
    /// The original has no phase and no useful quality here (it returns infinity), so there is nothing to compare. Our
    /// library says that the phase is liquid and that there is no quality.
    /// </summary>
    private static readonly string[] s_outputsWithoutCounterpart = ["Phase", "Q", "Qmass"];

    private static readonly string[] s_stateOutputs =
    [
        .. ParameterTable.StateProperties.Except(s_outputsWithoutCounterpart),
        .. ParameterTable.TransportProperties, "C", "O", "D", "H", "S", "U", "V", "L",
    ];

    private static readonly string[] s_mainOutputs = ["T", "P", "Dmass", "Hmass", "Smass", "Umass", "viscosity"];

    private static readonly string[] s_derivatives =
    [
        .. from constant in new[] { "P", "T", "Hmass", "Smass" }
           from of in DerivativeVariables
           from withRespectTo in DerivativeVariables
           where of != withRespectTo && of != constant && withRespectTo != constant
           select $"d({of})/d({withRespectTo})|{constant}",
    ];

    private static string[] DerivativeVariables => ["T", "P", "Dmass", "Hmass", "Smass"];

    public static IEnumerable<Case> Cases(SuiteContext context) =>
        Constants(context)
            .Concat(States(context, "state"))
            .Concat(WithOlderFits(context))
            .Concat(BoilingStates(context))
            .Concat(AtAndBeyondTheLimits(context))
            .Concat(WaysToWriteTheConcentration(context));

    private static IEnumerable<Case> Constants(SuiteContext context) =>
        from fluid in new[] { context.Fluid.Name, WithFraction(context, 0), WithFraction(context, 0.7) }.Distinct()
        from output in ParameterTable.Constants
        select Ask("constant", fluid, output, Inputs.None);

    /// <summary>All properties of random states, which are then searched from their own properties.</summary>
    private static IEnumerable<Case> States(SuiteContext context, string topic)
    {
        EvenSpread conditions = context.SpreadFor("incompressible " + topic);
        EvenSpread compositions = context.SpreadFor("incompressible fractions of " + topic);
        for (int i = 0; i < 4 * context.Rounds; i++)
        {
            string fluid = WithFraction(context, compositions.Next().First);
            (double u, double v) = conditions.Next();
            var state = new Inputs("T", TemperatureAt(context, fluid, u), "P", Math.Pow(10, 4 + 4 * v));

            foreach (string output in s_stateOutputs.Concat(s_derivatives))
            {
                yield return Ask(topic, fluid, output, state);
            }

            foreach (Case search in RoundTrips(context, fluid, state))
            {
                yield return search;
            }
        }
    }

    /// <summary>
    /// The data contain two fits of density and heat capacity for many liquids. A setting selects the older one.
    /// </summary>
    private static IEnumerable<Case> WithOlderFits(SuiteContext context)
    {
        using IDisposable restoration = Setting.Switch(Setting.ChebyshevFits);
        foreach (Case @case in States(context, "older fits"))
        {
            yield return @case;
        }
    }

    /// <summary>The pressure together with a property that the original calculated leads back to the state.</summary>
    private static IEnumerable<Case> RoundTrips(SuiteContext context, string fluid, Inputs state)
    {
        foreach (string given in new[] { "Dmass", "Hmass", "Smass" })
        {
            if (Original(context, fluid, given, state) is not { } value)
            {
                continue;
            }

            var inputs = new Inputs(given, value, "P", state.ValueOf("P"));
            foreach (string output in s_mainOutputs)
            {
                yield return Ask($"from {given}", fluid, output, inputs) with
                {
                    KnownValue = Original(context, fluid, output, state),
                };
            }

            yield return Ask($"from {given}", fluid, "T", inputs.Swapped()) with { KnownValue = state.ValueOf("T") };
        }
    }

    private static IEnumerable<Case> BoilingStates(SuiteContext context)
    {
        EvenSpread spread = context.SpreadFor("incompressible boiling");
        for (int i = 0; i < context.Rounds; i++)
        {
            (double u, double v) = spread.Next();
            string fluid = WithFraction(context, v);
            double temperature = TemperatureAt(context, fluid, u);
            foreach (string output in s_mainOutputs)
            {
                yield return Ask("boiling liquid", fluid, output, new Inputs("T", temperature, "Q", 0));
            }

            yield return Ask("boiling liquid", fluid, "P", new Inputs("T", temperature, "Q", 1));
        }
    }

    private static IEnumerable<Case> AtAndBeyondTheLimits(SuiteContext context)
    {
        const double RoundingError = 5e-10; // K
        FluidUnderTest liquid = context.Fluid;
        string fluid = WithFraction(context, context.SpreadFor("incompressible limits").Next().First);
        double[] temperatures =
        [
            liquid.MinimumTemperature, liquid.MinimumTemperature - 1e-6, liquid.MaximumTemperature,
            liquid.MaximumTemperature + 1e-6, TemperatureAt(context, fluid, 0), TemperatureAt(context, fluid, 0) - 1e-6,
            liquid.MaximumTemperature + RoundingError, TemperatureAt(context, fluid, 0) - RoundingError,
        ];
        double usual = TemperatureAt(context, fluid, 0.5);
        Inputs[] conditions =
        [
            .. temperatures.Select(temperature => new Inputs("T", temperature, "P", 1e6)),
            new("T", usual, "P", 0),
            new("T", usual, "P", -1),
            new("Hmass", 1e9, "P", 1e6),
            new("Hmass", -1e9, "P", 1e6),
            new("Smass", -1e6, "P", 1e6),
            new("Dmass", 1e5, "P", 1e6),
            new("Dmass", 1e-3, "P", 1e6),
            new("Hmass", 0, "Smass", 0),
            new("T", usual, "Dmass", 1000),
            new("T", usual, "P", 1e6, ImposedPhase: "liquid"),
        ];
        return from inputs in conditions
               from output in new[] { "T", "Dmass", "Hmass" }
               where !inputs.Has(output)
               select Ask("limits", fluid, output, inputs);
    }

    /// <summary>Missing and impossible concentrations are asked too. Those must be refused.</summary>
    private static IEnumerable<Case> WaysToWriteTheConcentration(SuiteContext context)
    {
        string name = context.Fluid.Name;
        double usual = TemperatureAt(context, name, 0.8);
        string[] texts =
        [
            name, $"{name}[]", $"{name}[0.2]", $"{name}-20%", $"{name}-0%", $"{name}[0.95]", $"{name}-130%",
        ];
        return from text in texts
               from output in new[] { "Dmass", "T_min", "T_freeze" }
               select Ask("ways to write", text, output, new Inputs("T", usual, "P", 1e6));
    }

    private static Case Ask(string topic, string fluid, string output, Inputs inputs) =>
        new(topic, new Question(fluid, output, inputs));

    private static double? Original(SuiteContext context, string fluid, string output, Inputs inputs) =>
        context.Original.Ask(new Question(fluid, output, inputs)).ValueOrNull;

    /// <summary>The name with a concentration, given as a share of the allowed range. Pure liquids have none.</summary>
    private static string WithFraction(SuiteContext context, double share)
    {
        string name = context.Fluid.Name;
        double Limit(string output) => Original(context, name, output, Inputs.None)!.Value;
        (double lowest, double highest) = (Limit("fraction_min"), Limit("fraction_max"));
        return FluidCatalog.IsPureLiquid(name)
            ? name
            : string.Create(CultureInfo.InvariantCulture, $"{name}[{lowest + share * (highest - lowest):R}]");
    }

    /// <summary>A temperature between the freezing point, where it is known, and the highest temperature.</summary>
    private static double TemperatureAt(SuiteContext context, string fluid, double share)
    {
        double freezing = Original(context, fluid, "T_freeze", Inputs.None) ?? 0;
        double lowest = Math.Max(context.Fluid.MinimumTemperature, freezing);
        return lowest + share * (context.Fluid.MaximumTemperature - lowest);
    }
}
