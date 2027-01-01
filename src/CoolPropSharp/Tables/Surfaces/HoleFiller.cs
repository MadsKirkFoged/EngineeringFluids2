namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// Gives a value to those nodes of a table that could not be calculated, because a decomposition needs a complete
/// matrix.
/// </summary>
/// <remarks>
/// Most holes belong to states that do not exist, such as a liquid below its freezing point. The values there only have
/// to be smooth, so that they do not disturb the others. But some holes belong to dilute gases whose viscosity can be
/// estimated. Those get the estimate, corrected so that it meets the calculated values without a jump.
/// </remarks>
internal static class HoleFiller
{
    /// <param name="rows">The values, with NaN for each hole. They are changed.</param>
    /// <param name="estimates">Estimates for the holes and for the values beside them, with NaN where there is none.</param>
    /// <returns>False when there is nothing but holes.</returns>
    public static bool TryFill(double[][] rows, double[][] estimates)
    {
        double[] known = [.. rows.SelectMany(row => row).Where(value => !double.IsNaN(value)).Order()];
        if (known.Length == 0)
        {
            return false;
        }

        double median = known[known.Length / 2];
        for (int i = 0; i < rows.Length; i++)
        {
            FillWithEstimates(rows[i], estimates[i]);
            FillWithLines(rows[i], median);
        }

        return true;
    }

    /// <summary>
    /// Fills all holes that have an estimate. Its error is known at the values beside them. A straight line connects these
    /// errors, and the error is taken as zero where there is no such value.
    /// </summary>
    private static void FillWithEstimates(double[] row, double[] estimates)
    {
        foreach ((int left, int right) in Gaps(row.Length, i => double.IsNaN(row[i]) && !double.IsNaN(estimates[i])))
        {
            (double leftError, double rightError) = (ErrorAt(left), ErrorAt(right));
            for (int i = left + 1; i < right; i++)
            {
                row[i] = estimates[i] + OnLine(leftError, rightError, left, right, i);
            }
        }

        double ErrorAt(int i) =>
            i >= 0 && i < row.Length && double.IsFinite(row[i] - estimates[i]) ? row[i] - estimates[i] : 0;
    }

    /// <summary>
    /// Connects the values on both sides of a hole by a straight line. At the ends of the row the last value is repeated.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="substitute">The value of a row that has nothing but holes.</param>
    private static void FillWithLines(double[] row, double substitute)
    {
        foreach ((int left, int right) in Gaps(row.Length, i => double.IsNaN(row[i])))
        {
            double? leftValue = left >= 0 ? row[left] : null;
            double? rightValue = right < row.Length ? row[right] : null;
            for (int i = left + 1; i < right; i++)
            {
                row[i] = OnLine(
                    leftValue ?? rightValue ?? substitute, rightValue ?? leftValue ?? substitute, left, right, i);
            }
        }
    }

    private static double OnLine(double leftValue, double rightValue, int left, int right, int i) =>
        leftValue + (rightValue - leftValue) * (i - left) / (right - left);

    /// <summary>
    /// Returns for each series of holes the index before and the one after it. They are -1 and the length at the ends of a row.
    /// </summary>
    private static List<(int Left, int Right)> Gaps(int length, Func<int, bool> isHole)
    {
        var gaps = new List<(int, int)>();
        int left = -1;
        for (int i = 0; i <= length; i++)
        {
            if (i == length || !isHole(i))
            {
                if (i > left + 1)
                {
                    gaps.Add((left, i));
                }

                left = i;
            }
        }

        return gaps;
    }
}
