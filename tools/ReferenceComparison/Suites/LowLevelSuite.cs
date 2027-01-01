using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// Functions of state objects that <c>PropsSI</c> does not offer: fugacity, derivatives of a mixture of liquid and
/// vapour, splined densities and the approximate saturation curves.
/// </summary>
/// <remarks>
/// The melting line and starting guesses cannot be compared, because the original does not offer them in its C
/// interface.
/// </remarks>
internal static class LowLevelSuite
{
    public static IEnumerable<Case> Cases(SuiteContext context) =>
        OfUniformFluid(context).Concat(OfMixture(context)).Concat(Ancillaries(context));

    private static IEnumerable<Case> OfUniformFluid(SuiteContext context) =>
        from state in context.SamplerFor("low level").SinglePhase(context.Rounds)
        from output in LowLevelOutputs.OfUniformFluid
        select context.Case(state.Region, output, state.Inputs);

    private static IEnumerable<Case> OfMixture(SuiteContext context)
    {
        FluidUnderTest fluid = context.Fluid;
        EvenSpread spread = context.SpreadFor("mixtures");
        for (int i = 0; i < 2 * context.Rounds; i++)
        {
            (double u, double v) = spread.Next();
            double temperature = fluid.MinimumTemperature
                + (0.02 + 0.97 * u) * (fluid.CriticalTemperature - fluid.MinimumTemperature);
            if (context.Ask("P", new Inputs("T", temperature, "Q", 0)) is not { } pressure)
            {
                continue;
            }

            var inputs = new Inputs("P", pressure, "Q", v * LowLevelOutputs.EndOfSpline);
            foreach (string output in LowLevelOutputs.OfMixture)
            {
                yield return context.Case("mixture", output, inputs);
            }
        }
    }

    private static IEnumerable<Case> Ancillaries(SuiteContext context)
    {
        FluidUnderTest fluid = context.Fluid;
        EvenSpread spread = context.SpreadFor("ancillaries");
        for (int i = 0; i < 2 * context.Rounds; i++)
        {
            (double u, _) = spread.Next();
            int quality = i % 2;
            double temperature = fluid.MinimumTemperature
                + 0.999 * u * (fluid.CriticalTemperature - fluid.MinimumTemperature);
            var inputs = new Inputs("T", temperature, "Q", quality);
            foreach (string output in new[] { LowLevelOutputs.AncillaryPressure, LowLevelOutputs.AncillaryDensity })
            {
                yield return context.Case("ancillary", output, inputs);
                if (context.Ask(output, inputs) is { } value)
                {
                    var inverse = new Inputs(LowLevelOutputs.PropertyOfAncillary(output), value, "Q", quality);
                    yield return context.Case("ancillary", LowLevelOutputs.AncillaryTemperature, inverse);
                }
            }
        }
    }
}
