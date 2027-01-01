namespace CoolPropSharp.Numerics;

/// <summary>Integrals of functions of temperature as <see cref="ChebyshevSeries"/>.</summary>
/// <remarks>The formulas are in J. C. Mason and D. C. Handscomb, Chebyshev Polynomials (2003), section 2.4.</remarks>
internal static class ChebyshevIntegration
{
    /// <summary>Returns a series whose derivative is the given one. Its constant is arbitrary.</summary>
    public static ChebyshevSeries Integral(this ChebyshevSeries series)
    {
        ReadOnlySpan<double> given = series.Coefficients;
        double halfWidth = (series.Upper - series.Lower) / 2;

        // The integral of T_k is (T_(k+1) / (k+1) - T_(k-1) / (k-1)) / 2 for k > 1, that of T_0 is T_1 and that of T_1
        // is T_2 / 4. Collected by degree: C_k = (c_(k-1) - c_(k+1)) / 2k, where c_0 counts twice.
        var integral = new double[given.Length + 1];
        for (int k = 1; k < integral.Length; k++)
        {
            double before = k == 1 ? 2 * given[0] : given[k - 1];
            double after = k + 1 < given.Length ? given[k + 1] : 0;
            integral[k] = halfWidth * (before - after) / (2 * k);
        }

        return new ChebyshevSeries(series.Lower, series.Upper, integral);
    }

    /// <summary>
    /// Returns the integral of y(T) / T. At constant pressure this turns a heat capacity into an entropy.
    /// </summary>
    /// <param name="series">The function y.</param>
    /// <param name="includedTemperature">
    /// The result is also exact at this temperature in K, even if it lies outside of the range of the series.
    /// </param>
    /// <remarks>
    /// y(T) / T is no polynomial, but one of sufficient degree has the same values up to rounding. That is only true
    /// within its interval. Outside, a polynomial of high degree leaves the function at once, so the interval is
    /// extended to the included temperature. The original does not do that: see 07-A10.6 in docs/DIFFERENCES.md.
    /// </remarks>
    public static ChebyshevSeries IntegralOverTemperature(this ChebyshevSeries series, double includedTemperature)
    {
        const int FirstDegree = 16;
        const int HighestDegree = 256;

        double lower = Math.Min(series.Lower, includedTemperature);
        double upper = Math.Max(series.Upper, includedTemperature);
        for (int degree = FirstDegree; ; degree *= 2)
        {
            ChebyshevSeries quotient = ChebyshevSeries.Interpolate(T => series.At(T) / T, lower, upper, degree);
            if (IsExact(quotient) || degree == HighestDegree)
            {
                return quotient.Integral();
            }
        }
    }

    /// <summary>The last coefficients show the size of those that were left out.</summary>
    private static bool IsExact(ChebyshevSeries series)
    {
        const double Negligible = 1e-15;
        ReadOnlySpan<double> coefficients = series.Coefficients;
        return LargestOf(coefficients[^3..]) <= Negligible * LargestOf(coefficients);
    }

    private static double LargestOf(ReadOnlySpan<double> values)
    {
        double largest = 0;
        foreach (double value in values)
        {
            largest = Math.Max(largest, Math.Abs(value));
        }

        return largest;
    }
}
