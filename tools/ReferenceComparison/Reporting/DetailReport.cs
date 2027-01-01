using ReferenceComparison.Judging;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Reporting;

/// <summary>A text file with the worst case of every fluid and output. Nothing is left out or shortened.</summary>
internal static class DetailReport
{
    public static void Write(string file, Options options, Comparison comparison, Tally tally)
    {
        using var output = new StreamWriter(file);
        Summary.Write(output, options, comparison, tally);

        foreach (IGrouping<Verdict, Tally.Group> kind in tally.Groups.GroupBy(group => group.Verdict))
        {
            WriteTitle(output, $"{Wording.Of(kind.Key)}: worst case of each fluid and output");
            foreach (Tally.Group group in kind)
            {
                WriteGroup(output, group);
            }
        }

        WriteDefects(output, tally);
        if (options.Suites.Any(suite => suite.Name == TablesSuite.Name))
        {
            WriteExcuses(output, tally);
        }

        WriteSkipped(output, comparison);
    }

    private static void WriteGroup(TextWriter output, Tally.Group group)
    {
        Finding worst = group.Worst;
        output.WriteLine(
            $"{group.Fluid}  {group.Output}  ({group.Suite}, {group.Count} times, worst: {worst.Case.Topic})");
        output.WriteLine($"    {worst.Case.Question}");
        output.WriteLine($"    original  {worst.Original}");
        output.WriteLine($"    ours      {worst.Ours}");
        output.WriteLine($"    {Wording.DifferenceOf(worst)}");
        if (worst.Defect is { } defect)
        {
            output.WriteLine($"    {defect.Reference} {defect.Title}");
        }

        if (worst.Note != "")
        {
            output.WriteLine($"    {worst.Note}");
        }
    }

    private static void WriteDefects(TextWriter output, Tally tally)
    {
        WriteTitle(output, "Known defects of the original that were met");
        foreach ((KnownDefect defect, string note, int count) in tally.Defects)
        {
            output.WriteLine($"{defect.Reference,-8} {defect.Title}: {count} times, {note}");
        }
    }

    /// <summary>All excuses for tables in the order in which they are tried, also those that were not needed.</summary>
    private static void WriteExcuses(TextWriter output, Tally tally)
    {
        WriteTitle(output, "Differences between tables: why they are accepted, and how often");
        foreach (string excuse in TablesJudge.AllExcuses)
        {
            output.WriteLine($"{tally.CountOfExcuse(excuse),7}  {excuse}");
        }
    }

    private static void WriteSkipped(TextWriter output, Comparison comparison)
    {
        WriteTitle(output, "Skipped, not compared");
        foreach ((string suite, string reason) in comparison.Skipped.All)
        {
            output.WriteLine($"{suite}: {reason}");
        }
    }

    private static void WriteTitle(TextWriter output, string title)
    {
        output.WriteLine();
        output.WriteLine($"==== {title} ====");
    }
}
