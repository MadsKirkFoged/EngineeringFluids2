using System.Collections.Immutable;

namespace CoolPropSharp.Mixtures.Transport;

/// <summary>
/// n1·s + n2·s^1.5 + n3·s² + n4·s^2.5, where s is the reduced residual entropy. For a pure fluid, one such curve describes gas and
/// liquid at all temperatures.
/// </summary>
internal readonly record struct EntropyPolynomial(double N1, double N2, double N3, double N4)
{
    /// <param name="factors">n1 to n4.</param>
    public static EntropyPolynomial Of(ImmutableArray<double> factors) =>
        new(factors[0], factors[1], factors[2], factors[3]);

    /// <summary>Returns the value for a reduced residual entropy of 0 or more.</summary>
    public double At(double entropy)
    {
        double root = Math.Sqrt(entropy);
        return entropy * (N1 + root * (N2 + root * (N3 + root * N4)));
    }

    /// <summary>Returns the derivative of the value with respect to the entropy.</summary>
    public double SlopeAt(double entropy)
    {
        double root = Math.Sqrt(entropy);
        return N1 + root * (1.5 * N2 + root * (2 * N3 + root * 2.5 * N4));
    }

    /// <summary>The curve that has the value of this one at the entropy divided by <paramref name="scale"/>.</summary>
    public EntropyPolynomial Stretched(double scale) =>
        new(N1 / scale, N2 / Math.Pow(scale, 1.5), N3 / (scale * scale), N4 / Math.Pow(scale, 2.5));
}
