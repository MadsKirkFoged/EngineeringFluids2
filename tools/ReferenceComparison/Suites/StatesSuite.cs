using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>Every property of the equation of state, at states all over the phase diagram.</summary>
internal static class StatesSuite
{
    public static IEnumerable<Case> Cases(SuiteContext context)
    {
        StateSampler sampler = context.SamplerFor("states");
        IEnumerable<SampleState> states = sampler.SinglePhase(context.Rounds)
            .Concat(sampler.Saturated(context.Rounds))
            .Concat(sampler.Metastable(context.Rounds));

        return from state in states
               from output in ParameterTable.StateProperties
               select context.Case(state.Region, output, state.Inputs);
    }
}
