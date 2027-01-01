namespace CoolPropSharp.Numerics;

/// <summary>A sum of powers.</summary>
internal static class Polynomial
{
    /// <summary>Returns c0 + c1·x + c2·x² + ... by Horner's scheme, which starts with the highest power.</summary>
    /// <param name="x">The variable.</param>
    /// <param name="coefficients">c0, c1, c2 and so on.</param>
    public static double At(double x, params ReadOnlySpan<double> coefficients)
    {
        double value = 0;
        for (int i = coefficients.Length - 1; i >= 0; i--)
        {
            value = value * x + coefficients[i];
        }

        return value;
    }

    /// <summary>Returns the derivative c1 + 2·c2·x + 3·c3·x² + ... of the same sum.</summary>
    /// <inheritdoc cref="At"/>
    public static double SlopeAt(double x, params ReadOnlySpan<double> coefficients)
    {
        double slope = 0;
        for (int i = coefficients.Length - 1; i >= 1; i--)
        {
            slope = slope * x + i * coefficients[i];
        }

        return slope;
    }
}
