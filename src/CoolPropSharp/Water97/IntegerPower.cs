namespace CoolPropSharp.Water97;

/// <summary>Powers with integer exponents. All tables of the formulation contain only such exponents.</summary>
internal static class IntegerPower
{
    /// <summary>
    /// Returns x to the power n. Repeated squaring is several times faster than <see cref="Math.Pow"/>, which matters
    /// because each property is a sum of up to 46 terms with two powers each.
    /// </summary>
    public static double Of(double x, int n)
    {
        double square = n < 0 ? 1 / x : x;
        double result = 1;
        for (int remaining = Math.Abs(n); remaining > 0; remaining >>= 1)
        {
            if ((remaining & 1) == 1)
            {
                result *= square;
            }

            square *= square;
        }

        return result;
    }
}
