using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// Derivatives requested by a text such as <c>d(Hmass)/d(T)|P</c>. There are thousands of combinations, so each state
/// takes the next part of the list, and all of them are covered over the fluids together.
/// </summary>
internal static class DerivativesSuite
{
    private const int FirstOrderPerState = 30;
    private const int SecondOrderPerState = 15;

    /// <summary>Properties that may stand anywhere in a derivative.</summary>
    private static readonly string[] s_everywhere =
        ["T", "P", "Dmolar", "Dmass", "Hmolar", "Hmass", "Smolar", "Smass", "Umolar", "Umass", "Tau", "Delta"];

    /// <summary>Properties that the original supports in derivatives of first order only.</summary>
    private static readonly string[] s_firstOrderOnly =
        ["Gmolar", "Gmass", "Cpmolar", "Cpmass", "Cvmolar", "Cvmass", "speed_of_sound"];

    private static readonly string[] s_alongSaturation =
        [.. s_everywhere, .. s_firstOrderOnly];

    private static readonly string[] s_firstOrder =
    [
        .. from numerator in s_everywhere.Concat(s_firstOrderOnly)
           from denominator in s_everywhere
           from constant in s_everywhere
           where AreIndependent(denominator, constant)
               && AreIndependent(numerator, denominator)
               && AreIndependent(numerator, constant)
           select $"d({numerator})/d({denominator})|{constant}",
    ];

    private static readonly string[] s_secondOrder =
    [
        .. from inner in s_firstOrder
           where !s_firstOrderOnly.Any(name => inner.StartsWith($"d({name})", StringComparison.Ordinal))
           from denominator in s_everywhere
           from constant in s_everywhere
           where AreIndependent(denominator, constant)
           select $"d({inner})/d({denominator})|{constant}",
    ];

    public static IEnumerable<Case> Cases(SuiteContext context)
    {
        StateSampler sampler = context.SamplerFor("derivatives");
        var firstOrder = new Rotation(s_firstOrder, context.Fluid.Name);
        var secondOrder = new Rotation(s_secondOrder, context.Fluid.Name);

        foreach (SampleState state in sampler.SinglePhase(context.Rounds).Concat(sampler.Metastable(context.Rounds)))
        {
            string[] outputs = [.. firstOrder.Next(FirstOrderPerState), .. secondOrder.Next(SecondOrderPerState)];
            foreach (string output in outputs)
            {
                yield return context.Case(state.Region, output, state.Inputs);
            }
        }

        foreach (SampleState state in sampler.Saturated(context.Rounds))
        {
            foreach (string property in s_alongSaturation)
            {
                yield return context.Case(state.Region, $"d({property})/d(T)|sigma", state.Inputs);
                yield return context.Case(state.Region, $"d({property})/d(P)|sigma", state.Inputs);
            }
        }
    }

    /// <summary>
    /// Temperature and tau, for example, are the same quantity in different clothes. A derivative that contains both is
    /// zero, one or infinite, and calculating it shows nothing but rounding.
    /// </summary>
    private static bool AreIndependent(string a, string b) => Quantity(a) != Quantity(b);

    private static string Quantity(string name) => name switch
    {
        "Tau" => "T",
        "Delta" => "D",
        _ => name.Replace("molar", "").Replace("mass", ""),
    };

    /// <summary>Hands out a long list in parts. Neighbours in the list are similar, so it takes wide steps.</summary>
    private sealed class Rotation(string[] items, string startName)
    {
        private readonly EvenSpread _spread = new(startName);

        public IEnumerable<string> Next(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return items[(int)(_spread.Next().First * items.Length)];
            }
        }
    }
}
