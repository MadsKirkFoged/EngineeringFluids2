using System.Diagnostics;
using System.IO.Enumeration;
using ReferenceComparison.Judging;
using ReferenceComparison.Libraries;
using ReferenceComparison.Reporting;
using ReferenceComparison.Sampling;
using ReferenceComparison.Suites;

namespace ReferenceComparison;

/// <summary>One run: all chosen suites for all chosen fluids.</summary>
internal sealed class Comparison(Options options)
{
    private readonly OriginalLibrary _original = new();
    private readonly Stopwatch _clock = new();

    /// <summary>
    /// Our side of the comparison. Only this side is timed: the tool itself asks the original many more questions, to
    /// choose states and to examine differences, so a time for the original would say nothing about its speed.
    /// </summary>
    public TimedLibrary Ours { get; } = new(options.CreateOurs());

    public SkippedCases Skipped { get; } = new();

    public IReadOnlyList<string> Fluids { get; } = ChooseFluids(options);

    public TimeSpan Elapsed => _clock.Elapsed;

    public bool StoppedByTimeLimit { get; private set; }

    /// <param name="observer">Sees every finding, also those that the tally only counts.</param>
    public Tally Run(Action<Finding>? observer = null)
    {
        _clock.Restart();
        var tally = new Tally();
        foreach (string name in Fluids)
        {
            if (LoadFluid(name) is not { } fluid)
            {
                continue;
            }

            var judge = new Judge(fluid, _original, Ours, new Tolerances(fluid));
            foreach (Suite suite in SuitesFor(name))
            {
                Skipped.BeginSuite(suite.Name);
                foreach (Finding finding in Compare(suite, fluid, judge))
                {
                    tally.Add(suite.Name, fluid.Name, finding);
                    observer?.Invoke(finding);
                }
            }
        }

        _clock.Stop();
        return tally;
    }

    private IEnumerable<Finding> Compare(Suite suite, FluidUnderTest fluid, Judge judge)
    {
        var context = new SuiteContext(fluid, _original, options.Rounds, options.Seed, Skipped);
        foreach (Case @case in suite.Cases(context))
        {
            if (_clock.Elapsed < options.TimeLimit)
            {
                yield return suite.Judge?.Invoke(@case, _original, Ours) ?? judge.Examine(@case);
            }
            else
            {
                StoppedByTimeLimit = true;
                Skipped.AddTooLate(@case.Question);
            }
        }
    }

    private IEnumerable<Suite> SuitesFor(string fluid) => options.Suites.Where(suite => suite.Covers(fluid));

    private FluidUnderTest? LoadFluid(string name)
    {
        try
        {
            return FluidCatalog.Load(name);
        }
        catch (OriginalCoolPropException error)
        {
            foreach (Suite suite in SuitesFor(name))
            {
                Skipped.BeginSuite(suite.Name);
                Skipped.Add($"all cases of {name}, because the original does not know its limits: {error.Message}");
            }

            return null;
        }
    }

    /// <summary>
    /// The fluids that the chosen suites cover. Every n-th goes to the same shard, which mixes fast and slow fluids.
    /// </summary>
    private static string[] ChooseFluids(Options options)
    {
        string[] known = FluidCatalog.All;
        IEnumerable<string> chosen = options.Fluids.Length == 0
            ? known
            : options.Fluids.SelectMany(pattern => MatchingFluids(pattern, known)).Distinct();
        IEnumerable<string> covered = chosen.Where(name => options.Suites.Any(suite => suite.Covers(name)));
        return [.. covered.Where((_, index) => index % options.ShardCount == options.Shard - 1)];
    }

    private static string[] MatchingFluids(string pattern, string[] known)
    {
        string[] matches =
            [.. known.Where(name => FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: true))];
        return matches.Length > 0
            ? matches
            : throw new ArgumentException($"No fluid is called '{pattern}'.");
    }
}
