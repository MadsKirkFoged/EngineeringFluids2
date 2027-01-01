using ReferenceComparison.Judging;
using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Reporting;

/// <summary>The result of a run on one screen.</summary>
internal static class Summary
{
    private const int WorstCasesShown = 6;
    private const int DefectsShown = 8;
    private const int LongestLine = 118;
    private const int LabelWidth = 20;
    private const int NumberWidth = 9;

    public static void Write(TextWriter output, Options options, Comparison comparison, Tally tally)
    {
        WriteHeader(output, options, comparison);
        WriteCounts(output, options, comparison, tally);
        WriteWorstFailures(output, tally);
        WriteKnownDefects(output, tally);
        output.WriteLine();
        output.WriteLine(Conclusion(options, comparison, tally));
    }

    private static void WriteHeader(TextWriter output, Options options, Comparison comparison)
    {
        TimedLibrary ours = comparison.Ours;
        output.WriteLine($"'{options.OursName}' compared with the original CoolProp 8.1.0");
        output.WriteLine(
            $"Shard {options.Shard}/{options.ShardCount}: {comparison.Fluids.Count} fluids, "
            + $"{options.Rounds} samples per region, seed '{options.Seed}', {comparison.Elapsed.TotalSeconds:F0} s");
        output.WriteLine(
            $"Our side: {ours.Calls} calls in {ours.Total.TotalSeconds:F1} s, "
            + $"slowest {ours.Slowest.TotalMilliseconds:F0} ms: {ours.SlowestQuestion}");
    }

    private static void WriteCounts(TextWriter output, Options options, Comparison comparison, Tally tally)
    {
        void WriteRow(string label, IEnumerable<object> cells) => output.WriteLine(
            $"{label,-LabelWidth}{string.Concat(cells.Select(cell => $"{cell,NumberWidth}"))}");

        Verdict[] verdicts = Enum.GetValues<Verdict>();
        IEnumerable<object> CountsOf(Suite[] suites) => verdicts
            .Select(verdict => suites.Sum(suite => tally.Count(suite.Name, verdict)))
            .Append(suites.Sum(suite => comparison.Skipped.CountIn(suite.Name)))
            .Cast<object>();

        output.WriteLine();
        WriteRow("", [.. verdicts.Select(Wording.ShortFor), "skipped"]);
        foreach (Suite suite in options.Suites)
        {
            WriteRow(suite.Name, CountsOf([suite]));
        }

        WriteRow("total", CountsOf(options.Suites));
    }

    /// <summary>Each entry is another fluid and output, so one cause does not fill the screen.</summary>
    private static void WriteWorstFailures(TextWriter output, Tally tally)
    {
        Tally.Group[] failures = [.. tally.FailedGroups];
        if (failures.Length == 0)
        {
            return;
        }

        // Take turns between the kinds of failure. Otherwise the one-sided ones would hide the wrong numbers.
        IEnumerable<Tally.Group> shown = failures
            .GroupBy(group => group.Verdict)
            .SelectMany(kind => kind.Select((group, rank) => (group, rank)))
            .OrderBy(entry => entry.rank)
            .Select(entry => entry.group)
            .Take(WorstCasesShown);

        output.WriteLine();
        output.WriteLine($"Worst failures ({Math.Min(WorstCasesShown, failures.Length)} of {failures.Length} groups):");
        foreach (Tally.Group group in shown)
        {
            Finding worst = group.Worst;
            output.WriteLine($"  {worst.Case.Question}");
            output.WriteLine(Shorten(
                $"    {Wording.Of(worst.Verdict)}, {group.Count} times; {Wording.DifferenceOf(worst)}; "
                + $"original {worst.Original}, ours {worst.Ours}"));
        }
    }

    private static void WriteKnownDefects(TextWriter output, Tally tally)
    {
        (KnownDefect Defect, string Note, int Count)[] defects = [.. tally.Defects];
        if (defects.Length == 0)
        {
            return;
        }

        output.WriteLine();
        output.WriteLine("Known defects of the original that were met (proof: docs/DIFFERENCES.md):");
        foreach ((KnownDefect defect, string note, int count) in defects.Take(DefectsShown))
        {
            output.WriteLine(Shorten($"  {defect.Reference,-8}{count,6} x {note}: {defect.Title}"));
        }

        if (defects.Length > DefectsShown)
        {
            output.WriteLine($"  and {defects.Length - DefectsShown} more lines, see --report");
        }
    }

    private static string Conclusion(Options options, Comparison comparison, Tally tally)
    {
        string result = tally switch
        {
            { Total: 0 } => "RESULT: NOTHING was compared.",
            { Failures: > 0 } => $"RESULT: {tally.Failures} of {tally.Total} comparisons FAILED.",
            _ => $"RESULT: no unexplained difference in {tally.Total} comparisons.",
        };
        if (tally.Unchecked > 0)
        {
            result += $"{Environment.NewLine}NOT CHECKED: {tally.Unchecked} of our values, where the original is wrong "
                + $"and has no other way to the right one.";
        }

        foreach ((string suite, double share) in tally.SuitesWithTooManyUnchecked(options.Suites))
        {
            result += $"{Environment.NewLine}FAILED: {share:P1} of the suite '{suite}' could not be checked. That is more than usual, "
                + $"so an error of ours may hide there. --report shows the reasons.";
        }

        return comparison.StoppedByTimeLimit ? result + " The time limit cut the run short." : result;
    }

    private static string Shorten(string line) => line.Length <= LongestLine ? line : line[..(LongestLine - 3)] + "...";
}
