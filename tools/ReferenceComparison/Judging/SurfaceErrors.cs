using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>How large the errors of our small surfaces may be, and whether they come from the size alone.</summary>
internal static class SurfaceErrors
{
    /// <summary>
    /// Tables have larger errors than elsewhere at the critical point, where the conductivity has a peak, beside a jump of the
    /// equation, and near vacuum.
    /// </summary>
    public static double UsualErrorAt(TableEvidence evidence)
    {
        const double Near = 0.02;
        const double ErrorBesideJump = 5e-3;
        const double ErrorBesideZero = 0.15;
        double? critical = evidence.At(Inputs.None).Right("T_critical");
        bool isAtPeak = evidence.Question.Output is "conductivity" or "Prandtl"
            && Math.Abs(evidence.Right("T") / critical - 1 ?? 1) < Near;
        return isAtPeak || evidence.Right("P") < SurfaceTablesJudge.NearlyVacuum ? SurfaceTablesJudge.UselessValue
            : IsBesideJump(evidence) ? ErrorBesideJump
            : IsBesideZero(evidence) ? ErrorBesideZero
            : SurfaceTablesJudge.LargestError;
    }

    /// <summary>
    /// Whether the equation gives a negative value for the vapour at a slightly lower temperature, for example for the conductivity
    /// of R1233zd(E) below 166.9 K, or is on its way to it. Tables contain logarithms, so they have a hole or a steep fall there.
    /// </summary>
    public static bool IsBesideZero(TableEvidence evidence)
    {
        const double SlightlyLower = 0.98;
        const double Half = 0.5; // No healthy property falls so quickly.
        double temperature = SlightlyLower * (evidence.Right("T") ?? double.NaN);
        return evidence.Question.Output is "viscosity" or "conductivity" or "Prandtl"
            && evidence.At(new Inputs("T", temperature, "Q", 1)).Right(evidence.Question.Output)
                <= Half * evidence.Right(evidence.Question.Output);
    }

    /// <summary>
    /// Whether the equation of the original has no viscosity or conductivity at a somewhat lower pressure, and ours has. We use
    /// another one there (04-16.5), and the values jump by up to 2 % where it begins, for example for R11.
    /// </summary>
    private static bool IsBesideJump(TableEvidence evidence)
    {
        double[] fractions = [0.9, 0.8, 0.7, 0.6, 0.5, 0.4];
        string output = evidence.Question.Output;
        double pressure = evidence.Right("P") ?? double.NaN;
        double temperature = evidence.Right("T") ?? double.NaN;
        return output is "viscosity" or "conductivity" or "Prandtl" && fractions.Any(fraction =>
        {
            var question = new Question(
                evidence.Table.WithoutTables, output, new Inputs("P", fraction * pressure, "T", temperature));
            return !evidence.OriginalLibrary.Ask(question).IsValue && evidence.OurLibrary.Ask(question).IsValue;
        });
    }

    /// <summary>
    /// Whether our error is only that of a small table. Then it must become much smaller, everywhere around the state, if the
    /// table has twice as many points in both directions. The error of a wrong formula would remain.
    /// </summary>
    public static bool ShrinksWithFinerTable(TableEvidence evidence)
    {
        const double FinerTable = 0.5;
        TableFluid finer = evidence.Table with { Options = TablesSuite.FinerSurface };
        // A finer table brings the errors nearer to a jump or hole, but does not remove them. So there the state alone is compared.
        bool isBesideGap = IsBesideJump(evidence) || IsBesideZero(evidence);
        double[] steps = isBesideGap ? [0] : [-0.01, -0.005, -0.002, 0, 0.002, 0.005, 0.01];
        double error = LargestErrorOf(evidence.Table.ToString());
        return error <= UsualErrorAt(evidence) && LargestErrorOf(finer.ToString()) <= FinerTable * error;

        double LargestErrorOf(string fluid) => steps
            .SelectMany(step => new[] { evidence.Beside(1, step), evidence.Beside(2, step) })
            .Select(near => near.ErrorOf(near.OurLibrary.Ask(near.Question with { Fluid = fluid })))
            .Where(error => !double.IsNaN(error))
            .DefaultIfEmpty(double.PositiveInfinity)
            .Max();
    }
}
