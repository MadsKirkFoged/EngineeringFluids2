using CoolPropSharp;
using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// The cubic equations of state SRK and PR. Every fluid that has them is compared together with its Helmholtz energy equation.
/// The questions are those of the suites for ordinary fluids.
/// </summary>
internal static class CubicSuite
{
    private static readonly string[] s_models = ["SRK", "PR"];

    /// <summary>Whether a name belongs to an ordinary fluid that also has the constants of a cubic equation.</summary>
    public static bool Covers(string name) =>
        FluidCatalog.IsOrdinary(name) && CubicFluid.All.Any(fluid =>
            fluid.Aliases.Prepend(fluid.Name).Contains(name, StringComparer.OrdinalIgnoreCase));

    public static IEnumerable<Case> Cases(SuiteContext context) =>
        from model in s_models
        let cubic = context with { Fluid = LoadForSampling($"{model}::{context.Fluid.Name}", context.Original) }
        from question in ConstantsSuite.Cases(cubic)
            .Concat(StatesSuite.Cases(cubic))
            .Concat(PairsSuite.Cases(cubic))
            .Concat(DerivativesSuite.Cases(cubic))
            .Concat(PhasesSuite.Cases(cubic))
        where !IsSlow(question)
        select question with { Topic = $"{model} {question.Topic}" };

    /// <summary>
    /// The original needs seconds to find a liquid from enthalpy and entropy, and a question may be repeated fifty times to see
    /// how much its answers scatter. So this pair is only asked for gases, and without an imposed phase, which has no effect.
    /// The unit tests cover the liquids.
    /// </summary>
    private static bool IsSlow(Case @case) =>
        @case.Question.Inputs is { HasEnthalpyAndEntropy: true } inputs
        && (inputs.ImposedPhase is not null || !@case.Topic.StartsWith("gas ", StringComparison.Ordinal));

    /// <summary>
    /// The states are chosen where the saturation curve exists. The lowest temperature that the original names, 0.3 times the
    /// critical one, is below its start for some fluids.
    /// </summary>
    public static FluidUnderTest LoadForSampling(string name, ILibrary original)
    {
        const double SmallStep = 1.005;
        FluidUnderTest fluid = FluidUnderTest.Load(name);
        double lowest = fluid.MinimumTemperature;
        while (!original.Ask(new Question(name, "P", new Inputs("T", lowest, "Q", 0))).IsValue)
        {
            lowest *= SmallStep;
        }

        return fluid with { MinimumTemperature = lowest };
    }
}
