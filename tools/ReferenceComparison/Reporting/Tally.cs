using ReferenceComparison.Judging;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Reporting;

/// <summary>Counts all findings and keeps the worst one of each kind.</summary>
internal sealed class Tally
{
    private readonly Dictionary<(string Suite, Verdict Verdict), int> _counts = [];
    private readonly Dictionary<GroupKey, Group> _groups = [];
    private readonly Dictionary<(KnownDefect Defect, string Note), int> _defects = [];
    private readonly Dictionary<string, int> _excuses = [];
    private readonly Dictionary<string, int> _unchecked = [];

    public int Total { get; private set; }

    public int Failures { get; private set; }

    /// <summary>Known defects where our value could not be checked with the original.</summary>
    public int Unchecked => _unchecked.Values.Sum();

    /// <summary>
    /// One group for each fluid, output, suite and verdict, the worst or most frequent first. Agreement is left out.
    /// </summary>
    public IEnumerable<Group> Groups => _groups.Values
        .OrderByDescending(group => group.Verdict)
        .ThenByDescending(group => group.Worst.Severity)
        .ThenByDescending(group => group.Count)
        .ThenBy(group => group.Fluid, StringComparer.Ordinal)
        .ThenBy(group => group.Output, StringComparer.Ordinal);

    public IEnumerable<Group> FailedGroups => Groups.Where(group => group.Worst.IsFailure);

    /// <summary>How often each known defect was met and what became of our value.</summary>
    public IEnumerable<(KnownDefect Defect, string Note, int Count)> Defects => _defects
        .Select(entry => (entry.Key.Defect, entry.Key.Note, entry.Value))
        .OrderBy(entry => entry.Defect.Reference, StringComparer.Ordinal);

    /// <summary>How often a judge of tables accepted the excuse with this name.</summary>
    public int CountOfExcuse(string name) => _excuses.GetValueOrDefault(name);

    /// <summary>
    /// The suites with so many unchecked values that an error of ours can hide among them, each with the share of these values.
    /// </summary>
    public IEnumerable<(string Suite, double Share)> SuitesWithTooManyUnchecked(IEnumerable<Suite> suites) =>
        from suite in suites
        let total = _counts.Where(entry => entry.Key.Suite == suite.Name).Sum(entry => entry.Value)
        let share = (double)_unchecked.GetValueOrDefault(suite.Name) / total
        where total >= Suite.FewestForShare && share > suite.LargestShareUnchecked
        select (suite.Name, share);

    public int Count(string suite, Verdict verdict) => _counts.GetValueOrDefault((suite, verdict));

    public void Add(string suite, string fluid, Finding finding)
    {
        Total++;
        _counts[(suite, finding.Verdict)] = Count(suite, finding.Verdict) + 1;
        if (finding.IsFailure)
        {
            Failures++;
        }

        if (finding.IsUnchecked)
        {
            _unchecked[suite] = _unchecked.GetValueOrDefault(suite) + 1;
        }

        if (finding.Defect is { } defect)
        {
            _defects[(defect, finding.Note)] = _defects.GetValueOrDefault((defect, finding.Note)) + 1;
        }

        if (finding.Excuse != "")
        {
            _excuses[finding.Excuse] = CountOfExcuse(finding.Excuse) + 1;
        }

        if (!finding.IsAgreement)
        {
            AddToGroup(new GroupKey(finding.Verdict, suite, fluid, finding.Case.Question.Output), finding);
        }
    }

    private void AddToGroup(GroupKey key, Finding finding)
    {
        if (!_groups.TryGetValue(key, out Group? group))
        {
            _groups[key] = new Group(key.Verdict, key.Suite, key.Fluid, key.Output, 1, finding);
            return;
        }

        _groups[key] = group with
        {
            Count = group.Count + 1,
            Worst = finding.Severity > group.Worst.Severity ? finding : group.Worst,
        };
    }

    private readonly record struct GroupKey(Verdict Verdict, string Suite, string Fluid, string Output);

    /// <summary>Similar findings, represented by their worst.</summary>
    public sealed record Group(
        Verdict Verdict, string Suite, string Fluid, string Output, int Count, Finding Worst);
}
