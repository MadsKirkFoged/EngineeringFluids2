namespace ReferenceComparison.Sampling;

/// <summary>
/// Everything that should have been compared but was not, with the reason. Nothing is dropped silently.
/// </summary>
internal sealed class SkippedCases
{
    private readonly Dictionary<string, List<string>> _reasonsBySuite = [];
    private readonly Dictionary<string, (int Count, Question First)> _tooLateBySuite = [];
    private string _suite = "";

    /// <summary>From now on skipped cases belong to this suite.</summary>
    public void BeginSuite(string suite) => _suite = suite;

    public void Add(string reason)
    {
        if (!_reasonsBySuite.TryGetValue(_suite, out List<string>? reasons))
        {
            _reasonsBySuite[_suite] = reasons = [];
        }

        reasons.Add(reason);
    }

    /// <summary>
    /// Counts a question that was not asked because the time was over. There can be more than a million of them, so only the first
    /// one of each suite is kept.
    /// </summary>
    public void AddTooLate(Question question) =>
        _tooLateBySuite[_suite] = _tooLateBySuite.TryGetValue(_suite, out (int Count, Question First) known)
            ? (known.Count + 1, known.First)
            : (1, question);

    public int CountIn(string suite) =>
        (_reasonsBySuite.TryGetValue(suite, out List<string>? reasons) ? reasons.Count : 0)
        + _tooLateBySuite.GetValueOrDefault(suite).Count;

    /// <summary>One line for each skipped case, but only one for all that were too late.</summary>
    public IEnumerable<(string Suite, string Reason)> All =>
        _reasonsBySuite.SelectMany(entry => entry.Value.Select(reason => (entry.Key, reason)))
            .Concat(_tooLateBySuite.Select(entry => (
                entry.Key,
                $"{entry.Value.Count} questions, because the time limit was reached; the first is {entry.Value.First}")));
}
