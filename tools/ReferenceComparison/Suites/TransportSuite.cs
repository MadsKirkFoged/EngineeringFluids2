using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>Viscosity, thermal conductivity, Prandtl number and surface tension.</summary>
internal static class TransportSuite
{
    /// <summary>Few outputs for each state, so there is time for more states than in the other suites.</summary>
    private const int ExtraRounds = 3;

    public static IEnumerable<Case> Cases(SuiteContext context)
    {
        StateSampler sampler = context.SamplerFor("transport");

        // About half of the fluids have no transport model. One round is enough to see that both libraries say so.
        int rounds = HasTransportModel(context) ? ExtraRounds * context.Rounds : 1;
        IEnumerable<SampleState> singlePhase = sampler.SinglePhase(rounds).Concat(sampler.Metastable(rounds));
        IEnumerable<SampleState> saturated = sampler.Saturated(ExtraRounds * context.Rounds);

        return from state in singlePhase.Concat(saturated)
               from output in ParameterTable.TransportProperties
               select context.Case(state.Region, output, state.Inputs);
    }

    /// <summary>A dense supercritical state, because some models fail for dilute gases.</summary>
    private static bool HasTransportModel(SuiteContext context)
    {
        FluidUnderTest fluid = context.Fluid;
        var denseState = new Inputs("T", 1.2 * fluid.CriticalTemperature, "Dmolar", 1.5 * fluid.CriticalMolarDensity);
        return context.Original.Ask(new Question(fluid.Name, "viscosity", denseState)).IsValue;
    }
}
