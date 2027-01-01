using System.Globalization;
using System.Text.Json;
using ReferenceComparison.Judging;
using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>
/// Mixtures of one phase: with the general library of fluids, with GERG-2004 and with GERG-2008. The phase is always imposed,
/// so no phase equilibrium is involved.
/// </summary>
/// <remarks>
/// The questions about a fluid concern its mixtures with every fluid that comes later in the catalog, so all fluids together
/// cover all pairs. Pairs without parameters are asked for as well: both libraries must refuse them. Only the
/// pairs that this library has in addition are left out, see section 6 of docs/DIFFERENCES.md.
/// </remarks>
internal static class MixtureSuite
{
    private const string General = "HEOS";

    private static readonly string[] s_backends = [General, "GERG2004", "GERG2008"];

    /// <summary>In K. The range of the GERG equations.</summary>
    private const double LowestTemperature = 60;
    private const double HighestTemperature = 700;

    private static readonly string[] s_constants =
        ["rhomolar_reducing", "molar_mass", "gas_constant", "T_min", "T_max", "p_max"];

    private static readonly string[] s_propertiesOfState =
    [
        "P", "Z", "alphar", "dalphar_dtau_constdelta", "dalphar_ddelta_consttau", "alpha0", "Bvirial", "Cvirial",
        "dBvirial_dT", "Umolar", "Hmolar", "Smolar", "Gmolar", "Cvmolar", "Cpmolar", "Cp0molar", "A", "Hmolar_residual",
        "Smolar_residual", "isothermal_compressibility", "isobaric_expansion_coefficient", "d(P)/d(T)|Dmolar",
    ];

    /// <summary>
    /// The original has none for the GERG equations, but we have. So they are only asked for with the general library.
    /// </summary>
    private static readonly string[] s_transportProperties = ["viscosity", "conductivity"];

    /// <summary>All fluids that can be mixed with the general library.</summary>
    public static readonly string[] Fluids = [.. FluidCatalog.All.Where(FluidCatalog.IsOrdinary)];

    private static readonly string[] s_predefined =
        [.. OriginalCoolProp.GlobalInformation("predefined_mixtures").Split(',').Distinct()];

    private static readonly Lazy<string[]> s_naturalGases = new(() =>
        [.. Fluids.Where(name => HasAnswer(new Question($"GERG2008::{name}", "molar_mass", Inputs.None)))]);

    /// <summary>These fluids have parameters for all pairs among them, so any number of them can be mixed.</summary>
    public static string[] NaturalGases => s_naturalGases.Value;

    public static IEnumerable<Case> Cases(SuiteContext context) =>
        Mixtures(context).SelectMany(mixture => CasesOf(mixture, context));

    /// <summary>Compares the two answers to a question of this suite.</summary>
    public static Finding Examine(Case @case, ILibrary original, ILibrary ours) =>
        new MixtureJudge(original, ours).Examine(@case);

    private static IEnumerable<string> Mixtures(SuiteContext context)
    {
        string first = context.Fluid.Name;
        int index = Array.IndexOf(Fluids, first);
        EvenSpread spread = context.SpreadFor("composition");
        foreach (string backend in s_backends)
        {
            foreach (string second in Fluids.Skip(index + 1).Where(second => !IsAddition(first, second)))
            {
                yield return NameOf(backend, [first, second], spread);
            }
        }

        foreach (string backend in s_backends.Where(_ => s_naturalGases.Value.Contains(first)))
        {
            yield return NameOf(backend, SeveralGases(first), spread, isLastAbsent: false);
            yield return NameOf(backend, SeveralGases(first), spread, isLastAbsent: true);
        }

        foreach (string mixture in PredefinedMixturesFor(first))
        {
            yield return $"{General}::{mixture}";
        }
    }

    /// <summary>The original has no parameters for these pairs, but we have. So there is nothing to compare.</summary>
    private static readonly HashSet<(string, string)> s_additions = ReadAdditions();

    private static bool IsAddition(string first, string second) =>
        s_additions.Contains((first, second)) || s_additions.Contains((second, first));

    private static HashSet<(string, string)> ReadAdditions()
    {
        using JsonDocument file = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "added_binary_pairs.json")));
        return [.. file.RootElement.EnumerateArray().Select(
            pair => (pair.GetProperty("Name1").GetString()!, pair.GetProperty("Name2").GetString()!))];
    }

    /// <summary>The predefined mixtures do not belong to a fluid. These are examined together with this one.</summary>
    public static IEnumerable<string> PredefinedMixturesFor(string fluid) =>
        s_predefined.Where((_, i) => i % Fluids.Length == Array.IndexOf(Fluids, fluid));

    /// <summary>A natural gas and the four that follow in the list, which starts again after its end.</summary>
    private static string[] SeveralGases(string first)
    {
        const int Count = 5;
        string[] all = s_naturalGases.Value;
        int start = Array.IndexOf(all, first);
        return [.. Enumerable.Range(start, Count).Select(i => all[i % all.Length])];
    }

    /// <summary>The name of a mixture with a composition that depends on the seed.</summary>
    public static string NameOf(string backend, string[] names, EvenSpread spread, bool isLastAbsent = false)
    {
        const double SmallestShare = 0.02;
        double[] shares = [.. names.Select(_ => SmallestShare + spread.Next().First)];
        if (isLastAbsent)
        {
            shares[^1] = 0;
        }

        return NameOf(backend, names, shares);
    }

    /// <summary>The name of a mixture. The shares do not have to add up to 1.</summary>
    public static string NameOf(string backend, string[] names, double[] shares)
    {
        // Rounded fractions have a short name. The last present one makes the sum exactly 1.
        int last = Array.FindLastIndex(shares, share => share > 0);
        decimal[] fractions = [.. shares.Select(share => Math.Round((decimal)(share / shares.Sum()), 6))];
        fractions[last] += 1 - fractions.Sum();
        IEnumerable<string> parts = names.Zip(
            fractions, (name, fraction) => string.Create(CultureInfo.InvariantCulture, $"{name}[{fraction}]"));
        return $"{backend}::{string.Join('&', parts)}";
    }

    private static IEnumerable<Case> CasesOf(string mixture, SuiteContext context)
    {
        Case Ask(string topic, string output, Inputs inputs) => new(topic, new Question(mixture, output, inputs));

        yield return Ask("constants", "T_reducing", Inputs.None);
        if (context.Original.Ask(new Question(mixture, "T_reducing", Inputs.None)).ValueOrNull is not { } reducing)
        {
            yield break;
        }

        foreach (string constant in s_constants)
        {
            yield return Ask("constants", constant, Inputs.None);
        }

        double density = context.Original.Ask(new Question(mixture, "rhomolar_reducing", Inputs.None)).Value;
        EvenSpread spread = context.SpreadFor(mixture);
        for (int round = 0; round < context.Rounds; round++)
        {
            (double x, double y) = spread.Next();
            double temperature = Math.Clamp(reducing * (0.65 + 1.5 * x), LowestTemperature, HighestTemperature);
            Inputs state = new("T", temperature, "Dmolar", density * 2.6 * y * y, "gas");
            bool isGeneral = mixture.StartsWith(General, StringComparison.Ordinal);
            foreach (string property in isGeneral ? [.. s_propertiesOfState, .. s_transportProperties] : s_propertiesOfState)
            {
                yield return Ask("temperature and density", property, state);
            }

            if (context.Original.Ask(new Question(mixture, "P", state)).ValueOrNull is not ({ } pressure and > 0))
            {
                continue;
            }

            foreach (string phase in (string[])["gas", "liquid"])
            {
                yield return Ask(
                    $"temperature and pressure, {phase}", "Dmolar", new Inputs("T", temperature, "P", pressure, phase));
            }
        }
    }

    private static bool HasAnswer(Question question) => new OriginalLibrary().Ask(question).IsValue;
}
