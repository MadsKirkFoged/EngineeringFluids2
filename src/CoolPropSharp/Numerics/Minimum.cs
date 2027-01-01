namespace CoolPropSharp.Numerics;

/// <summary>Finds the smallest value of a function.</summary>
internal static class Minimum
{
    /// <summary>Part of the interval that remains after each step: 0.618..., the inverse of the golden ratio.</summary>
    private static readonly double s_remainingPart = (Math.Sqrt(5) - 1) / 2;

    /// <summary>
    /// Golden section search: W. H. Press et al., Numerical Recipes (2007), section 10.2.
    /// </summary>
    /// <param name="function">A function that first falls and then rises within the interval.</param>
    /// <param name="lower">One end of the interval.</param>
    /// <param name="upper">The other end.</param>
    /// <returns>
    /// The position of the minimum with about eight digits. More are impossible, because the function hardly changes
    /// next to its minimum.
    /// </returns>
    public static double Golden(Func<double, double> function, double lower, double upper)
    {
        const double Accuracy = 1e-8;
        double accepted = Accuracy * Math.Max(Math.Abs(lower), Math.Abs(upper));

        double left = upper - s_remainingPart * (upper - lower);
        double right = lower + s_remainingPart * (upper - lower);
        double leftValue = function(left);
        double rightValue = function(right);
        while (Math.Abs(upper - lower) > accepted)
        {
            if (leftValue < rightValue)
            {
                (upper, right, rightValue) = (right, left, leftValue);
                left = upper - s_remainingPart * (upper - lower);
                leftValue = function(left);
            }
            else
            {
                (lower, left, leftValue) = (left, right, rightValue);
                right = lower + s_remainingPart * (upper - lower);
                rightValue = function(right);
            }
        }

        return leftValue < rightValue ? left : right;
    }
}
