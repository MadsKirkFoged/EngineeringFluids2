using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>Every input pair together with every phase that can be imposed, right or wrong.</summary>
internal static class PhasesSuite
{
    private static readonly string[] s_phases =
        ["liquid", "gas", "twophase", "supercritical", "supercritical_gas", "supercritical_liquid"];

    public static IEnumerable<Case> Cases(SuiteContext context) =>
        from state in States(context)
        from pair in InputPairs.WithoutQuality.Append(InputPairs.PressureTemperature)
        let first = context.Ask(pair.First, state.Inputs)
        let second = context.Ask(pair.Second, state.Inputs)
        where first is not null && second is not null
        from phase in s_phases
        let inputs = new Inputs(pair.First, first.Value, pair.Second, second.Value, phase)
        from output in new[] { "T", "P", "Dmolar", "Phase" }
        where !inputs.Has(output)
        select context.Case($"{state.Region} imposed as {phase}", output, inputs);

    /// <summary>One state for each region, and more of them only with more rounds than usual.</summary>
    private static IEnumerable<SampleState> States(SuiteContext context)
    {
        FluidUnderTest fluid = context.Fluid;
        EvenSpread spread = context.SpreadFor("phases");
        int rounds = (context.Rounds + 2) / 3;
        for (int i = 0; i < rounds; i++)
        {
            (double u, double v) = spread.Next();
            double boiling = fluid.MinimumTemperature
                + (0.1 + 0.85 * u) * (fluid.CriticalTemperature - fluid.MinimumTemperature);
            if (context.Ask("P", new Inputs("T", boiling, "Q", 0)) is { } pressure)
            {
                yield return new("liquid", new Inputs("T", boiling, "P", (1.1 + v) * pressure));
                yield return new("dense liquid", new Inputs("T", boiling, "P", (1.1 + v) * fluid.CriticalPressure));
                yield return new("gas", new Inputs("T", boiling, "P", (0.1 + 0.8 * v) * pressure));
                yield return new("mixture", new Inputs("P", pressure, "Q", 0.1 + 0.8 * v));
            }

            // The hottest states must stay within the range. Far above it, several of them have the same enthalpy.
            double warm = (1.02 + 0.98 * u * Math.Min(1, fluid.MaximumTemperature / fluid.CriticalTemperature - 1.02))
                * fluid.CriticalTemperature;
            yield return new("supercritical", new Inputs("T", warm, "P", (1.1 + 3 * v) * fluid.CriticalPressure));
            yield return new("supercritical gas", new Inputs("T", warm, "P", 0.9 * v * fluid.CriticalPressure));
        }
    }
}
