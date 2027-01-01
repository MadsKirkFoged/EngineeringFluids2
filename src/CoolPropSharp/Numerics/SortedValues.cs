namespace CoolPropSharp.Numerics;

/// <summary>Finds the place of a number among ascending ones.</summary>
internal static class SortedValues
{
    /// <summary>
    /// Returns the index of the interval that contains a number. Beyond the ends it is the first or last one.
    /// </summary>
    /// <param name="values">At least two ascending numbers.</param>
    /// <param name="number">The number.</param>
    /// <returns>An index i from 0 to Length - 2: the number lies between values[i] and values[i + 1].</returns>
    public static int IntervalOf(double[] values, double number)
    {
        int found = Array.BinarySearch(values, number);
        int last = found >= 0 ? found : ~found - 1;
        return Math.Clamp(last, 0, values.Length - 2);
    }
}
