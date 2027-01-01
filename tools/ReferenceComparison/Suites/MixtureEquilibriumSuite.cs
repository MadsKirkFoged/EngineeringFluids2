using CoolPropSharp;
using ReferenceComparison.Judging;
using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// Mixtures of 2 to 21 components in which one or two phases can exist: from temperature and pressure, with a vapour quality,
/// and from other pairs of properties.
/// </summary>
/// <remarks>
/// Every fluid is mixed with a few others, which depend on the seed. The components of GERG-2008 are also mixed with several
/// others, with much methane as in a natural gas, and with hydrogen, helium and water, which boil at very different
/// temperatures. The predefined mixtures are spread over all fluids. Fluids with constants for cubic equations are also mixed
/// with SRK and PR, and with a component such as "Ethane-SRK" in the general library.
/// </remarks>
internal static class MixtureEquilibriumSuite
{
    private const string General = "HEOS";

    private static readonly string[] s_widelyBoiling = ["Hydrogen", "Helium", "Water"];

    private static readonly Lazy<string[]> s_cubicFluids = new(() => [.. MixtureSuite.Fluids.Where(CubicSuite.Covers)]);

    public static IEnumerable<Case> Cases(SuiteContext context) =>
        Mixtures(context).SelectMany(mixture => CasesOf(mixture, context));

    /// <summary>Compares the two answers to a question of this suite.</summary>
    public static Finding Examine(Case @case, ILibrary original, ILibrary ours) =>
        new MixtureEquilibriumJudge(original, ours).Examine(@case);

    private static IEnumerable<string> Mixtures(SuiteContext context)
    {
        const int PartnersOfFluid = 3;
        string first = context.Fluid.Name;
        EvenSpread spread = context.SpreadFor("equilibrium");
        string[] others = [.. MixtureSuite.Fluids.Where(name => name != first)];
        for (int i = 0; i < PartnersOfFluid; i++)
        {
            yield return MixtureSuite.NameOf(General, [first, others[(int)(spread.Next().First * others.Length)]], spread);
        }

        foreach (string mixture in MixtureSuite.PredefinedMixturesFor(first))
        {
            yield return $"{General}::{mixture}";
        }

        if (MixtureSuite.NaturalGases.Contains(first))
        {
            foreach (string mixture in MixturesOfGases(first, spread))
            {
                yield return mixture;
            }
        }

        if (CubicSuite.Covers(first))
        {
            foreach (string mixture in MixturesWithCubics(first, spread))
            {
                yield return mixture;
            }
        }
    }

    /// <summary>
    /// The cubic equations need no parameters for a pair, so everything can be mixed. The general library does need them.
    /// </summary>
    private static IEnumerable<string> MixturesWithCubics(string first, EvenSpread spread)
    {
        const int SeveralComponents = 4;
        string[] others = [.. s_cubicFluids.Value.Where(name => name != first)];
        string Other() => others[(int)(spread.Next().First * others.Length)];
        foreach (string backend in (string[])["SRK", "PR"])
        {
            yield return MixtureSuite.NameOf(backend, [first, Other()], spread);
            string[] several = [first, .. Enumerable.Range(1, SeveralComponents - 1).Select(_ => Other())];
            yield return MixtureSuite.NameOf(backend, [.. several.Distinct()], spread);
        }

        if (MixtureSuite.NaturalGases.Contains(first))
        {
            string second = first == "Methane" ? "Ethane" : "Methane";
            yield return MixtureSuite.NameOf(General, [$"{first}-SRK", second], spread);
            yield return MixtureSuite.NameOf(General, [$"{first}-PengRobinson", $"{second}-PengRobinson"], spread);
        }
    }

    private static IEnumerable<string> MixturesOfGases(string first, EvenSpread spread)
    {
        const int FewestComponents = 3;
        string[] all = MixtureSuite.NaturalGases;
        foreach (string backend in (string[])[General, "GERG2008"])
        {
            string[] others = [.. s_widelyBoiling.Where(name => name != first)];
            yield return MixtureSuite.NameOf(
                backend, [first, others[(int)(spread.Next().First * others.Length)]], spread);

            int count = FewestComponents + (int)(spread.Next().First * (all.Length + 1 - FewestComponents));
            int start = Array.IndexOf(all, first);
            string[] several = [.. Enumerable.Range(start, count).Select(i => all[i % all.Length])];
            yield return MixtureSuite.NameOf(backend, several, spread);
            yield return NameOfNaturalGas(backend, several, spread);
        }

        yield return NameOfNaturalGas("GERG2004", ["Nitrogen", "CarbonDioxide", "Ethane", first], spread);
    }

    /// <summary>Much methane with a little of other gases.</summary>
    private static string NameOfNaturalGas(string backend, string[] others, EvenSpread spread)
    {
        const string Methane = "Methane";
        const double LargestShare = 0.1; // in relation to methane
        string[] names = [Methane, .. others.Where(name => name != Methane).Distinct()];
        double[] shares = [.. names.Select(name => name == Methane ? 1 : LargestShare * (0.01 + spread.Next().First))];
        return MixtureSuite.NameOf(backend, names, shares);
    }

    private static IEnumerable<Case> CasesOf(string mixture, SuiteContext context)
    {
        if (TypicalTemperature(mixture, context.Original) is not { } typical)
        {
            yield break;
        }

        EvenSpread spread = context.SpreadFor($"equilibrium of {mixture}");
        for (int round = 0; round < context.Rounds; round++)
        {
            (double x, double y) = spread.Next();
            double temperature = Math.Max(61, typical * (0.5 + 0.65 * x)); // GERG begins at 60 K.
            double pressure = Math.Pow(10, 4 + 3.3 * y); // 0.1 to 200 bar
            var known = new Inputs("T", temperature, "P", pressure);
            yield return new Case("temperature and pressure", new Question(mixture, "Dmolar", known));
            yield return new Case("temperature and pressure", new Question(mixture, "Q", known.Swapped()));
            foreach (Case @case in RoundTrips(mixture, known, chosen: spread.Next().First))
            {
                yield return @case;
            }

            double coldTemperature = Math.Max(61, typical * (0.55 + 0.42 * x));
            double lowPressure = Math.Pow(10, 4 + 2.6 * y);
            double someQuality = spread.Next().First;
            string property = PropertyOfTwoPhases.Outputs[round % PropertyOfTwoPhases.Outputs.Length];
            yield return new Case(
                "properties of two phases",
                new Question(mixture, property, new Inputs("T", coldTemperature, "Q", someQuality)));
            foreach (double quality in (double[])[0, someQuality, 1])
            {
                yield return new Case(
                    "vapour quality", new Question(mixture, "P", new Inputs("T", coldTemperature, "Q", quality)));
                yield return new Case(
                    "vapour quality", new Question(mixture, "T", new Inputs("Q", quality, "P", lowPressure)));
            }

            var saturated = new Inputs("T", coldTemperature, "Q", round % 2);
            yield return new Case(
                "slope of the phase boundary", new Question(mixture, PhaseBoundarySlope.Output, saturated));
        }
    }

    /// <summary>
    /// The reducing temperature, which is not far from the critical one. The original has 1 K for cubic equations. The average
    /// of the critical temperatures takes its place there. Null if the original does not know the mixture.
    /// </summary>
    private static double? TypicalTemperature(string mixture, ILibrary original)
    {
        const double NoTemperature = 1;
        double? reducing = original.Ask(new Question(mixture, "T_reducing", Inputs.None)).ValueOrNull;
        if (reducing != NoTemperature)
        {
            return reducing;
        }

        var model = (MixtureModel)Fluid.Load(mixture);
        string backend = mixture[..mixture.IndexOf("::", StringComparison.Ordinal)];
        return model.Components.Zip(model.Composition, (name, fraction) =>
            fraction * original.Ask(new Question($"{backend}::{name}", "T_critical", Inputs.None)).Value).Sum();
    }

    /// <summary>
    /// Pairs of properties that belong to a known state. Our library calculates them, because the original has other energies
    /// for the same state, see 08-5. If the state has two phases, its other properties are compared as well.
    /// </summary>
    /// <param name="mixture">The name of the mixture.</param>
    /// <param name="known">Temperature and pressure of the state.</param>
    /// <param name="chosen">
    /// A number from 0 to 1 that selects one of the less common pairs. Asking for all of them would take too long.
    /// </param>
    private static IEnumerable<Case> RoundTrips(string mixture, Inputs known, double chosen)
    {
        (double temperature, double pressure) = (known.ValueOf("T"), known.ValueOf("P"));
        if (StateOrNull(mixture, known) is not MixtureState state)
        {
            yield break;
        }

        if (state.VapourQuality is not null)
        {
            foreach (string property in PropertyOfTwoPhases.Outputs)
            {
                yield return new Case("properties of two phases", new Question(mixture, property, known));
            }
        }

        Inputs[] pairs =
        [
            new("Hmolar", state[Property.MolarEnthalpy], "P", pressure),
            new("P", pressure, "Smolar", state[Property.MolarEntropy]),
        ];
        foreach (Inputs pair in pairs)
        {
            yield return new Case("other properties", new Question(mixture, "T", pair), temperature);
        }

        var density = new Inputs("Dmolar", state.MolarDensity, "T", temperature);
        yield return new Case("other properties", new Question(mixture, "P", density), state.Pressure);

        (string Output, string First, string Second)[] lessCommon =
        [
            ("P", "Hmolar", "T"), ("P", "Smolar", "T"), ("P", "T", "Umolar"), ("T", "P", "Umolar"), ("T", "Dmolar", "Hmolar"),
            ("T", "Dmolar", "Smolar"), ("T", "Dmolar", "Umolar"), ("T", "Hmolar", "Smolar"),
        ];
        int count = lessCommon.Length;
        if (state.Model is CubicModel)
        {
            count--; // The original needs half a minute for enthalpy with entropy, the last pair.
        }

        (string output, string first, string second) = lessCommon[(int)(chosen * count)];
        var pairOfState = new Inputs(first, ValueOf(first), second, ValueOf(second));
        yield return new Case("other properties", new Question(mixture, output, pairOfState), ValueOf(output));

        double ValueOf(string name) => name switch
        {
            "T" => temperature,
            "P" => pressure,
            "Dmolar" => state.MolarDensity,
            "Hmolar" => state[Property.MolarEnthalpy],
            "Smolar" => state[Property.MolarEntropy],
            _ => state[Property.MolarInternalEnergy],
        };
    }

    private static FluidState? StateOrNull(string mixture, Inputs known)
    {
        try
        {
            return Fluid.Load(mixture).StateAt(
                Property.Temperature, known.ValueOf("T"), Property.Pressure, known.ValueOf("P"));
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }
}
