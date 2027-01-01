namespace CoolPropSharp.Tests.Saturation;

internal static class Spaced
{
    /// <summary>
    /// Returns evenly spaced values from one end to the other. Both ends are included exactly, without a rounding error
    /// that would put them outside the range.
    /// </summary>
    public static IEnumerable<double> Evenly(double from, double to, int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            yield return from + ((to - from) * i / steps);
        }

        yield return to;
    }
}
