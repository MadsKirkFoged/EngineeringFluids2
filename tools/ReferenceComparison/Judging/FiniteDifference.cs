namespace ReferenceComparison.Judging;

/// <summary>Helps to calculate right values from differences between neighbouring states.</summary>
internal static class FiniteDifference
{
    /// <summary>
    /// Repeats an estimate with smaller and smaller steps and returns the one that changed least. Large steps suffer
    /// from the curvature of the function, small ones from rounding.
    /// </summary>
    /// <param name="estimate">Returns the estimate for a step, or null where the original has no answer.</param>
    /// <param name="largestStep">The first step.</param>
    /// <param name="halvings">How often the step is halved.</param>
    /// <returns>Null when fewer than two neighbouring steps gave a result.</returns>
    public static double? WithBestStep(Func<double, double?> estimate, double largestStep, int halvings)
    {
        double? best = null;
        double smallestChange = double.PositiveInfinity;
        double? previous = estimate(largestStep);
        for (int i = 1; i <= halvings; i++)
        {
            double? current = estimate(Math.ScaleB(largestStep, -i));
            if (Math.Abs(current - previous ?? double.PositiveInfinity) is var change && change < smallestChange)
            {
                (best, smallestChange) = (current, change);
            }

            previous = current;
        }

        return best;
    }
}
