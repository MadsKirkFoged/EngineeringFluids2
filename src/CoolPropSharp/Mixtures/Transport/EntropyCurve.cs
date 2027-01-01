namespace CoolPropSharp.Mixtures.Transport;

/// <summary>The curve of a fluid and how far it can be trusted.</summary>
/// <param name="Polynomial">The curve.</param>
/// <param name="HighestEntropy">
/// The highest reduced residual entropy at which the curve is known to be right. It is infinite when that is not known.
/// </param>
internal sealed record EntropyCurve(EntropyPolynomial Polynomial, double HighestEntropy)
{
    /// <summary>The value of the curve in the known part, and beyond it that of a straight line that continues the curve.</summary>
    public double StraightAt(double entropy) => entropy <= HighestEntropy
        ? Polynomial.At(entropy)
        : Polynomial.At(HighestEntropy) + (entropy - HighestEntropy) * Polynomial.SlopeAt(HighestEntropy);

    /// <summary>
    /// How uncertain the value of the curve is because the entropy is too high: the difference from the straight line. It is 0 in the
    /// known part.
    /// </summary>
    public double DoubtAt(double entropy) => Math.Abs(Polynomial.At(entropy) - StraightAt(entropy));
}
