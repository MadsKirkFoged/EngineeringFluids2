using ReferenceComparison.Judging;
using ReferenceComparison.Libraries;
using ReferenceComparison.Reporting;
using ReferenceComparison.Sampling;
using ReferenceComparison.Suites;

namespace ReferenceComparison;

/// <summary>
/// Shows that the comparison can be trusted: it finds errors that were added on purpose, and it reports none where
/// there are none.
/// </summary>
internal static class SelfTest
{
    /// <summary>
    /// A fluid with a difficult critical region, one without transport model, a light one, a blend, one whose transport
    /// properties come from corresponding states, a pure liquid, a brine, humid air, and one with PC-SAFT. The ordinary
    /// fluids are also mixed with others.
    /// </summary>
    private static readonly string[] s_fluids =
    [
        FluidCatalog.Water, "Propyne", "Helium", "R410A", "R141b", "INCOMP::DowJ", "INCOMP::MEG", FluidCatalog.HumidAir,
        "PCSAFT::PROPANE",
    ];

    /// <summary>
    /// Tables are only tested with one fluid that has no transport model, and with a blend. This takes most of the time.
    /// </summary>
    private static readonly string[] s_fluidsOfTables = ["Propyne", "R407C"];

    private static readonly Suite[] s_suitesOfEquations = [.. Suite.All.Where(suite => suite.Name != TablesSuite.Name)];

    private static readonly Suite[] s_suiteOfTables = [.. Suite.All.Where(suite => suite.Name == TablesSuite.Name)];

    public static bool Run(TextWriter output)
    {
        bool[] results =
        [
            FindsNothingBetweenIdenticalLibraries(output),
            ForgivesRoundingNoise(output),
            ForgivesMoreExactSolver(output),
            FindsEveryDisturbance(output),
            KnowsRightSaturationDerivatives(output),
        ];
        bool passed = results.All(result => result);
        output.WriteLine(passed ? "Self-test passed." : "Self-test FAILED.");
        return passed;
    }

    private static bool FindsNothingBetweenIdenticalLibraries(TextWriter output)
    {
        bool passed = true;
        foreach ((string kind, Options options) in OptionsFor("original"))
        {
            Tally tally = new Comparison(options).Run();
            passed &= Report(output, tally.Total > 0 && !tally.Groups.Any(),
                $"{kind}: the original agrees with itself in {tally.Total} comparisons");
        }

        return passed;
    }

    /// <summary>
    /// Round trips are left out. For enthalpy with entropy a change in the last digit can make the original miss the
    /// known state by up to 1e-3, and it would be right to report that about our library. The same holds for humid air,
    /// where most questions are searches. In the phase equilibria of mixtures, some searches of the original end far from
    /// equilibrium (M7), and the last digit decides where.
    /// </summary>
    private static bool ForgivesRoundingNoise(TextWriter output)
    {
        bool passed = true;
        foreach ((string kind, Options options) in OptionsFor("nudged"))
        {
            Suite[] suites =
            [
                .. options.Suites.Where(suite => suite.Name is not ("pairs" or "humid-air" or "mixture-equilibrium")),
            ];
            Tally tally = new Comparison(options with { Suites = suites }).Run();
            passed &= Report(output, tally.Failures == 0,
                $"{kind}: changes in the last digit cause {tally.Failures} failures in {tally.Total} comparisons");
        }

        return passed;
    }

    private static bool ForgivesMoreExactSolver(TextWriter output)
    {
        (_, Options options) = OptionsFor("refined")[0]; // Tables do not use this solver.
        Tally tally = new Comparison(options).Run();
        return Report(output, tally.Failures == 0,
            $"a more exact solver causes {tally.Failures} failures in {tally.Total} comparisons");
    }

    private static bool FindsEveryDisturbance(TextWriter output)
    {
        var findings = new List<Finding>();
        foreach ((_, Options options) in OptionsFor("disturbed"))
        {
            new Comparison(options).Run(findings.Add);
        }

        var ours = new SharpLibrary();

        bool passed = true;
        foreach (Disturbance disturbance in DisturbedLibrary.Disturbances)
        {
            Finding[] all = [.. findings.Where(finding => IsDisturbedBy(disturbance, finding, ours))];
            Finding[] disturbed = [.. all.Where(finding => IsOriginalUsable(finding, ours))];
            Finding[] others = [.. all.Except(disturbed)];
            int found = disturbed.Count(finding => finding.IsFailure);
            int overlooked = all.Count(finding => finding.IsAgreement);
            int excused = disturbed.Count(finding => !finding.IsFailure && !finding.IsAgreement);
            string whereOriginalFails = others.Length == 0 ? ""
                : $". Where the original itself is wrong: {others.Count(finding => finding.IsFailure)} of {others.Length} found";
            passed &= Report(output, overlooked == 0 && found >= disturbance.SmallestShareFound * disturbed.Length && found > 0,
                $"{disturbance.Description}: {found} found, {overlooked} overlooked, "
                + $"{excused} lost in the scatter of the original{whereOriginalFails}");
        }

        // The judge of tables asks us for more properties of the same state. A wrong density rightly makes them suspicious.
        int invented = findings.Count(finding => finding.IsFailure
            && !TableFluid.IsTable(finding.Case.Question.Fluid)
            && !DisturbedLibrary.Disturbances.Any(disturbance => disturbance.Concerns(finding.Case.Question)));
        return passed & Report(output, invented == 0, $"undisturbed properties cause {invented} failures");
    }

    /// <summary>
    /// The derivative along saturation between liquid and vapour is a known defect. The value that replaces it is
    /// checked against a difference between two neighbouring states.
    /// </summary>
    private static bool KnowsRightSaturationDerivatives(TextWriter output)
    {
        const double Step = 0.01;
        const double Temperature = 300;
        const double TruncationError = 1e-6;

        var original = new OriginalLibrary();
        FluidUnderTest water = FluidUnderTest.Load("Water");
        bool passed = true;
        foreach (string property in new[] { "Hmass", "Dmass" })
        {
            var question = new Question("Water", $"d({property})/d(T)|sigma", new Inputs("T", Temperature, "Q", 0.5));
            double ValueAt(double t) =>
                original.Ask(new Question("Water", property, new Inputs("T", t, "Q", 0.5))).Value;
            double expected = (ValueAt(Temperature + Step) - ValueAt(Temperature - Step)) / (2 * Step);

            Answer wrong = original.Ask(question);
            double? repaired = SaturationDerivatives.OfMixture(
                new Evidence(water, question, wrong, wrong, original, original));
            passed &= Report(output, repaired is { } value && Math.Abs(value / expected - 1) < TruncationError,
                $"right value of {question}: {repaired:G9}, from differences {expected:G9}, original {wrong.Value:G9}");
        }

        return passed;
    }

    /// <summary>
    /// A disturbance counts only where it changed the answer. Zero, for example, cannot be scaled. In tables it can also happen
    /// to change our answer into that of the original.
    /// </summary>
    private static bool IsDisturbedBy(Disturbance disturbance, Finding finding, SharpLibrary ours)
    {
        Question question = finding.Case.Question;
        bool isConcerned = disturbance == DisturbedLibrary.Disturbances.FirstOrDefault(other => other.Concerns(question));
        return isConcerned
            && AreDifferent(finding.Ours, finding.Original)
            && (!TableFluid.IsTable(question.Fluid) || AreDifferent(finding.Ours, ours.Ask(question)));
    }

    /// <summary>
    /// Whether the original agrees with us as long as nothing is disturbed. In tables it often does not, beside the saturation
    /// curve and near the critical point. Then only the equations are left to judge us, and no table agrees with them exactly, so
    /// small errors must remain hidden there.
    /// </summary>
    private static bool IsOriginalUsable(Finding finding, SharpLibrary ours)
    {
        const double SameValue = 1e-6;
        if (!TableFluid.IsTable(finding.Case.Question.Fluid))
        {
            return true;
        }

        Answer undisturbed = ours.Ask(finding.Case.Question);
        return undisturbed.IsValue == finding.Original.IsValue
            && (!undisturbed.IsValue
                || Math.Abs(undisturbed.Value - finding.Original.Value) <= SameValue * Math.Abs(finding.Original.Value));
    }

    private static bool AreDifferent(Answer a, Answer b) => a.Kind != b.Kind || (a.IsValue && a.Value != b.Value);

    /// <summary>The two runs that every test consists of.</summary>
    private static (string Kind, Options Options)[] OptionsFor(string ours) =>
    [
        ("equations", new() { OursName = ours, Fluids = s_fluids, Rounds = 1, Suites = s_suitesOfEquations }),
        ("tables", new() { OursName = ours, Fluids = s_fluidsOfTables, Rounds = 1, Suites = s_suiteOfTables }),
    ];

    private static bool Report(TextWriter output, bool passed, string text)
    {
        output.WriteLine($"{(passed ? "ok    " : "FAILED")}  {text}");
        return passed;
    }
}
