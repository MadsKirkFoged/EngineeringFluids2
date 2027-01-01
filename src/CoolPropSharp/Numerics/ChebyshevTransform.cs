using System.Collections.Concurrent;

namespace CoolPropSharp.Numerics;

/// <summary>
/// The way from the values of a function to its Chebyshev series of one degree. The function is evaluated at the
/// Chebyshev-Lobatto points, which lie densely at both ends of an interval and are ends themselves.
/// </summary>
/// <remarks>All cosines are calculated once for each degree, because a fit needs the same ones for every interval.</remarks>
internal sealed class ChebyshevTransform
{
    /// <summary>A program uses very few different degrees.</summary>
    private static readonly ConcurrentDictionary<int, ChebyshevTransform> s_transforms = new();

    private readonly int _degree;

    /// <summary>The cosine for each point, from 1 to -1.</summary>
    private readonly double[] _cosines;

    /// <summary>The number by which the value at point i is multiplied for coefficient k, at [k·(degree + 1) + i].</summary>
    private readonly double[] _factors;

    private ChebyshevTransform(int degree)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(degree, 1);

        // All cosines needed below, for angles from 0 to 2 pi in steps of pi / degree.
        int fullTurn = 2 * degree;
        double[] cosines = [.. Enumerable.Range(0, fullTurn).Select(i => Math.Cos(Math.PI * i / degree))];
        _degree = degree;
        _cosines = cosines[..(degree + 1)];
        _factors = new double[(degree + 1) * (degree + 1)];
        for (int k = 0; k <= degree; k++)
        {
            for (int i = 0; i <= degree; i++)
            {
                _factors[k * (degree + 1) + i] = HalfAtEnds(i) * cosines[i * k % fullTurn];
            }
        }
    }

    public static ChebyshevTransform OfDegree(int degree) =>
        s_transforms.GetOrAdd(degree, static key => new ChebyshevTransform(key));

    /// <summary>One of the points, in descending order: number 0 is the upper end of the interval.</summary>
    public double PointAt(int index, double lower, double upper) =>
        index == 0 ? upper
        : index == _degree ? lower
        : (lower + upper) / 2 + (upper - lower) / 2 * _cosines[index];

    /// <summary>A discrete cosine transform.</summary>
    /// <param name="values">The values of a function at all points.</param>
    /// <returns>The coefficients of the polynomial that agrees with the function there.</returns>
    public double[] CoefficientsOf(ReadOnlySpan<double> values)
    {
        var coefficients = new double[_degree + 1];
        for (int k = 0; k < coefficients.Length; k++)
        {
            ReadOnlySpan<double> factors = _factors.AsSpan(k * coefficients.Length, coefficients.Length);
            double sum = 0;
            for (int i = 0; i < factors.Length; i++)
            {
                sum += values[i] * factors[i];
            }

            coefficients[k] = 2 * HalfAtEnds(k) * sum / _degree;
        }

        return coefficients;
    }

    /// <summary>The first and the last terms count half, both among the points and among the coefficients.</summary>
    private double HalfAtEnds(int index) => index == 0 || index == _degree ? 0.5 : 1;
}
