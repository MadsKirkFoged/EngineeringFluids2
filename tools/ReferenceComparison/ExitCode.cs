using ReferenceComparison.Reporting;

namespace ReferenceComparison;

/// <summary>What the process returns, so that scripts can react.</summary>
internal static class ExitCode
{
    public const int Success = 0;
    public const int DifferencesFound = 1;
    public const int WrongUsage = 2;

    /// <summary>No difference was found, but the time limit cut the run short or nothing at all was compared.</summary>
    public const int Incomplete = 3;

    /// <summary>The data of our library are not those that <see cref="Libraries.CorrectedNumber"/> expects.</summary>
    public const int WrongData = 4;

    public static int For(Tally tally, Comparison comparison, Options options) =>
        tally.Failures > 0 || tally.SuitesWithTooManyUnchecked(options.Suites).Any() ? DifferencesFound
        : comparison.StoppedByTimeLimit || tally.Total == 0 ? Incomplete
        : Success;
}
