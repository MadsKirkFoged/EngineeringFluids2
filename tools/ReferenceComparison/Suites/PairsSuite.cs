using ReferenceComparison.Judging;
using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// Round trips. A state is calculated from temperature and density (or quality), which needs no iteration. Then every
/// other pair of its properties is used as input and has to lead back to the same state.
/// </summary>
internal static class PairsSuite
{
    /// <summary>These identify the state completely; more outputs would repeat what the states suite tests.</summary>
    private static readonly string[] s_stateVariables = ["T", "P", "Dmolar", "Smolar"];

    /// <summary>These say whether the state is taken for one phase or two.</summary>
    private static readonly string[] s_labels = ["Phase", "Q"];

    public static IEnumerable<Case> Cases(SuiteContext context)
    {
        StateSampler sampler = context.SamplerFor("pairs");

        // This suite asks many questions for each state, so it uses fewer states than the others.
        int rounds = (context.Rounds + 1) / 2;
        IEnumerable<Case> singlePhase =
            from state in KnownStates(context, sampler.SinglePhase(rounds))
            from question in RoundTrips(context, state, [InputPairs.PressureTemperature, .. InputPairs.WithoutQuality])
            select question;
        IEnumerable<Case> saturated =
            from state in KnownStates(context, sampler.Saturated(rounds))
            from question in RoundTrips(context, state, [.. InputPairs.WithQuality, .. InputPairs.WithoutQuality])
            select question;

        return singlePhase.Concat(saturated);
    }

    private static IEnumerable<KnownState> KnownStates(SuiteContext context, IEnumerable<SampleState> samples) =>
        samples.Select(sample => KnownState.Calculate(context, sample)).OfType<KnownState>();

    private static IEnumerable<Case> RoundTrips(
        SuiteContext context, KnownState state, (string First, string Second)[] pairs)
    {
        for (int i = 0; i < pairs.Length; i++)
        {
            (string first, string second) = pairs[i];
            var inputs = new Inputs(first, state[first], second, state[second]);

            // The order of the two inputs must not matter, so every other pair is given the other way round.
            Inputs ordered = i % 2 == 0 ? inputs : inputs.Swapped();

            // Saturated liquid is the last liquid and also the first mixture. Without a quality among the inputs the
            // last digit decides what it is called, so the labels are not worth comparing.
            bool isAmbiguous = state["Q"] is 0 or 1 && !inputs.Has("Q") && !inputs.Has("Qmass");
            string[] outputs = isAmbiguous ? s_stateVariables : [.. s_stateVariables, .. s_labels];
            foreach (string output in outputs.Where(output => !inputs.Has(output)))
            {
                yield return context.Case($"{state.Region} from {first},{second}", output, ordered, state[output]);
            }
        }
    }

    /// <summary>A state whose properties the original calculated by direct evaluation.</summary>
    private sealed class KnownState(string region, Dictionary<string, double> values)
    {

        private static readonly string[] s_properties =
        [
            "T", "P", "Dmolar", "Dmass", "Hmolar", "Hmass", "Smolar", "Smass", "Umolar", "Umass", "Q", "Phase",
        ];

        public string Region => region;

        /// <summary>For one component the quality by mass equals the quality by amount.</summary>
        public double this[string name] => values[name == "Qmass" ? "Q" : name];

        public static KnownState? Calculate(SuiteContext context, SampleState sample)
        {
            var question = new Question(context.Fluid.Name, "Dmolar", sample.Inputs);
            if (!sample.Inputs.Has("Q"))
            {
                // Start from temperature and density, because pressure and temperature need an iteration.
                Answer density = context.Original.Ask(question);
                if (!density.IsValue)
                {
                    context.Skipped.Add($"no known state for a round trip: {question} gives {density}");
                    return null;
                }

                question = question.At(new Inputs("T", sample.Inputs.ValueOf("T"), "Dmolar", density.Value));
                if (context.Fluid.IsPseudoPure)
                {
                    // Only the original is asked here.
                    var evidence = new Evidence(
                        context.Fluid, question, density, density, context.Original, context.Original);
                    if (BlendStates.Describe(evidence) is not { } inputs)
                    {
                        context.Skipped.Add(
                            $"no known state for a round trip: {question} boils at an unknown pressure");
                        return null;
                    }

                    question = question.At(inputs);
                }
            }

            var values = new Dictionary<string, double>();
            foreach (string property in s_properties)
            {
                Answer answer = context.Original.Ask(question.For(property));
                if (!answer.IsValue)
                {
                    context.Skipped.Add($"no known state for a round trip: {question.For(property)} gives {answer}");
                    return null;
                }

                values[property] = answer.Value;
            }

            return new KnownState(sample.Region, values);
        }

    }
}
