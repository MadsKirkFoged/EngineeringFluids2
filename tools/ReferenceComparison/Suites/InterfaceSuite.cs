using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// Names, spellings and limits. Most of these calls are wrong on purpose: the libraries have to agree not only about
/// numbers, but also about what is an error.
/// </summary>
internal static class InterfaceSuite
{
    public static IEnumerable<Case> Cases(SuiteContext context) =>
    [
        .. AllNames(context),
        .. MisspelledOutputs(context),
        .. MisspelledInputs(context),
        .. FluidNames(context),
        .. InputsThatNeedNoState(context),
        .. ImposedPhases(context),
        .. BeyondTheLimits(context),

        // Asked once only, because the original takes up to four seconds to give up.
        context.Case("enthalpy and entropy out of reach", "T", new Inputs("Hmolar", 1e9, "Smolar", -1e6)),
        .. AtSaturation(context),
        .. QuestionsForTheWrongPhase(context),
    ];

    private static IEnumerable<Case> AllNames(SuiteContext context) =>
        ParameterTable.AllNames.Select(name => context.Case("name of an output", name, WarmGas(context.Fluid)));

    private static IEnumerable<Case> MisspelledOutputs(SuiteContext context)
    {
        string[] outputs =
        [
            "", " ", "hmass", "t", "Enthalpy", "D&H", "D ",
            "d(P)/d(T)", "(P)/d(Dmolar)|T", "x(P)/y(Dmolar)|T", "d(P)/d(Dmolar)|t", "d(P)/d(Nonsense)|T",
            "d(P)/d(T)|sigma", "d(Z)/d(T)|P", "d(viscosity)/d(T)|P",
            "d(d(G)/d(T)|P)/d(T)|P", "d(d(Cpmass)/d(T)|P)/d(T)|P", "d(d(P)/d(Dmolar)|T)/d(Dmolar)|T",
            "d(T)/d(P)|P", "d(P)/d(P)|T", "d(T)/d(T)|P", "d(P)/d(T)|T",
        ];
        return outputs.Select(output => context.Case("spelling of an output", output, WarmGas(context.Fluid)));
    }

    private static IEnumerable<Case> MisspelledInputs(SuiteContext context)
    {
        FluidUnderTest fluid = context.Fluid;
        double warm = 1.5 * fluid.CriticalTemperature;
        Inputs[] wrongInputs =
        [
            new("t", warm, "P", 1e5),
            new("Temperature", warm, "P", 1e5),
            new("T", warm, "T", warm),
            new("P", 1e5, "P", 1e5),
            new("Tau", 0.5, "Delta", 0.1),
            new("Hmolar", 1e4, "Umolar", 1e4),
            new("Hmass", 1e5, "Smolar", 50),
            new("T", warm, "viscosity", 1e-5),
            new("", 0, "", 0),
        ];
        return wrongInputs.Select(inputs => context.Case("choice of inputs", "Cpmass", inputs));
    }

    private static IEnumerable<Case> FluidNames(SuiteContext context)
    {
        string name = context.Fluid.Name;
        string[] spellings =
        [
            $"HEOS::{name}", $"?::{name}", $"HEOS::HEOS::{name}", $"heos::{name}", $"NoBackend::{name}",
            $"{name} ", $" {name}", $"{name}[1.0]", $"{name}[0.5]", $"{name}[1.5]", $"{name}[", $"{name}[half]",
            name.ToUpperInvariant(), name.ToLowerInvariant(), "NoSuchFluid", "",
        ];
        return spellings.Select(spelling =>
            new Case("spelling of a fluid", new Question(spelling, "Dmolar", WarmGas(context.Fluid))));
    }

    /// <summary>Constants ignore the inputs, and an output that is also an input is returned unchecked.</summary>
    private static IEnumerable<Case> InputsThatNeedNoState(SuiteContext context) =>
    [
        context.Case("unused inputs", "T_critical", new Inputs("Nonsense", 1, "Rubbish", 2)),
        context.Case("unused inputs", "molar_mass", new Inputs("T", -300, "P", -1)),
        context.Case("echoed input", "T", new Inputs("T", -300, "P", 1e5)),
        context.Case("echoed input", "P", new Inputs("T", 300, "P", -5)),
        context.Case("echoed input", "T", new Inputs("T", 300, "T", 300)),
    ];

    private static IEnumerable<Case> ImposedPhases(SuiteContext context)
    {
        Inputs gas = WarmGas(context.Fluid);
        string[] phases =
        [
            "gas", "phase_gas", "iphase_gas", "supercritical_gas", "liquid", "supercritical", "supercritical_liquid",
            "twophase", "unknown", "not_imposed", "solid", "GAS", "", "gas|liquid",
        ];
        foreach (string phase in phases)
        {
            yield return context.Case("imposed phase", "Dmolar", gas with { ImposedPhase = phase });
        }

        yield return context.Case("imposed phase", "Dmolar", gas with { ImposedPhase = "gas", Name2 = "P|gas" });
    }

    private static IEnumerable<Case> BeyondTheLimits(SuiteContext context)
    {
        FluidUnderTest fluid = context.Fluid;
        double warm = 1.5 * fluid.CriticalTemperature;
        double cold = 0.9 * fluid.MinimumTemperature;

        (string Topic, Inputs Inputs)[] conditions =
        [
            ("negative temperature", new("T", -1, "P", 1e5)),
            ("zero temperature", new("T", 0, "P", 1e5)),
            ("negative pressure", new("T", warm, "P", -1e5)),
            ("zero pressure", new("T", warm, "P", 0)),
            ("negative density", new("T", warm, "Dmolar", -1)),
            ("zero density", new("T", warm, "Dmolar", 0)),
            ("extreme density", new("T", warm, "Dmolar", 1e3 * fluid.CriticalMolarDensity)),
            ("far above maximum temperature", new("T", 3 * fluid.MaximumTemperature, "P", 1e5)),
            ("above maximum pressure", new("T", warm, "P", 2 * fluid.MaximumPressure)),
            ("below minimum temperature", new("T", cold, "P", 1e5)),
            ("below minimum temperature", new("T", cold, "P", 1e-3)),
            ("below minimum temperature", new("T", cold, "Q", 0)),
            ("below minimum temperature", new("T", cold, "Q", 1)),
            ("above critical temperature", new("T", 1.001 * fluid.CriticalTemperature, "Q", 0)),
            ("above critical pressure", new("P", 1.001 * fluid.CriticalPressure, "Q", 1)),
            ("at the critical point", new("T", fluid.CriticalTemperature, "P", fluid.CriticalPressure)),
            ("at the critical point", new("T", fluid.CriticalTemperature, "Dmolar", fluid.CriticalMolarDensity)),
            ("rounding error above the critical point", new("T", fluid.CriticalTemperature * (1 + 5e-13), "Q", 0)),
            ("rounding error above the critical point", new("P", fluid.CriticalPressure * (1 + 5e-13), "Q", 0)),
            ("quality below zero", new("T", 0.9 * fluid.CriticalTemperature, "Q", -0.1)),
            ("quality above one", new("T", 0.9 * fluid.CriticalTemperature, "Q", 1.1)),
            ("quality above one", new("P", 0.5 * fluid.CriticalPressure, "Qmass", 1.1)),
            ("enthalpy out of reach", new("P", 1e5, "Hmolar", -1e9)),
            ("enthalpy out of reach", new("P", 1e5, "Hmolar", 1e9)),
            ("entropy out of reach", new("P", 1e5, "Smolar", -1e6)),
            ("entropy out of reach", new("T", warm, "Smolar", 1e6)),
            ("energy out of reach", new("Dmolar", fluid.CriticalMolarDensity, "Umolar", -1e9)),
        ];

        return from condition in conditions
               from output in new[] { "Dmolar", "Hmolar", "Phase" }
               where !condition.Inputs.Has(output)
               select context.Case(condition.Topic, output, condition.Inputs);
    }

    /// <summary>Pressure and temperature on the saturation line do not tell how much of the fluid is vapour.</summary>
    private static IEnumerable<Case> AtSaturation(SuiteContext context)
    {
        FluidUnderTest fluid = context.Fluid;
        double temperature = Math.Max(0.8 * fluid.CriticalTemperature, 1.02 * fluid.MinimumTemperature);
        var question = new Question(fluid.Name, "P", new Inputs("T", temperature, "Q", 0));
        Answer pressure = context.Original.Ask(question);
        if (!pressure.IsValue)
        {
            context.Skipped.Add($"no saturation pressure: {question} gives {pressure}");
            yield break;
        }

        // The original refuses pressures within one part per million of saturation.
        foreach (double distance in new[] { -3e-6, -5e-7, 0, 5e-7, 3e-6 })
        {
            yield return context.Case(
                "at saturation", "Dmolar", new Inputs("T", temperature, "P", pressure.Value * (1 + distance)));
        }
    }

    private static IEnumerable<Case> QuestionsForTheWrongPhase(SuiteContext context)
    {
        // Half of the critical pressure lies above the triple point of every fluid.
        var mixture = new Inputs("P", 0.5 * context.Fluid.CriticalPressure, "Q", 0.5);
        yield return context.Case("two-phase mixture", "speed_of_sound", mixture);
        yield return context.Case("two-phase mixture", "viscosity", mixture);
        yield return context.Case("two-phase mixture", "conductivity", mixture);
        yield return context.Case("two-phase mixture", "Prandtl", mixture);
        yield return context.Case("single phase", "surface_tension", WarmGas(context.Fluid));
        yield return context.Case("single phase", "Qmass", WarmGas(context.Fluid));
    }

    /// <summary>An unproblematic state: any trouble comes from the names, not from the numbers.</summary>
    private static Inputs WarmGas(FluidUnderTest fluid) => new("T", 1.5 * fluid.CriticalTemperature, "P", 1e5);
}
