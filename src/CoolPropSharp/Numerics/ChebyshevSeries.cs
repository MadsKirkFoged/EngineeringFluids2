namespace CoolPropSharp.Numerics;

/// <summary>
/// A polynomial on one interval, written as a sum of Chebyshev polynomials: y = c0 T0(u) + c1 T1(u) + ...,
/// where u runs from -1 to 1 while x runs from <see cref="Lower"/> to <see cref="Upper"/>.
/// </summary>
/// <remarks>
/// This form keeps full accuracy at high degree, unlike a sum of powers, and the size of the last coefficients
/// shows how well a function is represented. The formulas are in J. C. Mason and D. C. Handscomb, Chebyshev
/// Polynomials (2003). An x outside the interval extrapolates, which is only safe very close to it.
/// </remarks>
internal sealed class ChebyshevSeries
{
    private readonly double[] _coefficients;

    /// <param name="lower">Start of the interval.</param>
    /// <param name="upper">End of the interval.</param>
    /// <param name="coefficients">c0, c1, ... The degree is one less than their number.</param>
    public ChebyshevSeries(double lower, double upper, params ReadOnlySpan<double> coefficients)
    {
        if (!(lower < upper) || coefficients.IsEmpty)
        {
            throw new ArgumentException(
                InvariantText.Of($"A Chebyshev series needs lower < upper and at least one coefficient; "
                + $"got {lower}, {upper} and {coefficients.Length} coefficients."));
        }

        Lower = lower;
        Upper = upper;
        _coefficients = coefficients.ToArray();
    }

    public double Lower { get; }

    public double Upper { get; }

    public int Degree => _coefficients.Length - 1;

    public ReadOnlySpan<double> Coefficients => _coefficients;

    /// <summary>
    /// Returns the polynomial that agrees with a function at the <paramref name="degree"/> + 1 Chebyshev-Lobatto
    /// points. They lie densely at both ends, which are points themselves.
    /// </summary>
    public static ChebyshevSeries Interpolate(Func<double, double> function, double lower, double upper, int degree)
    {
        ChebyshevTransform transform = ChebyshevTransform.OfDegree(degree);
        var values = new double[degree + 1];
        for (int i = 0; i <= degree; i++)
        {
            values[i] = function(transform.PointAt(i, lower, upper));
        }

        return new ChebyshevSeries(lower, upper, transform.CoefficientsOf(values));
    }

    /// <summary>The value at x, by Clenshaw's recurrence.</summary>
    public double At(double x)
    {
        double u = ((2 * x) - (Upper + Lower)) / (Upper - Lower);
        double next = 0;
        double afterNext = 0;
        for (int k = Degree; k > 0; k--)
        {
            (next, afterNext) = ((2 * u * next) - afterNext + _coefficients[k], next);
        }

        return (u * next) - afterNext + _coefficients[0];
    }

    /// <summary>The derivative dy/dx as a new series on the same interval.</summary>
    public ChebyshevSeries Derivative()
    {
        if (Degree == 0)
        {
            return new ChebyshevSeries(Lower, Upper, 0);
        }

        // Recurrence for dy/du, from the highest degree down: d[k-1] = d[k+1] + 2 k c[k], with d[0] halved.
        // Two spare zeros at the end start it.
        var derivative = new double[Degree + 2];
        for (int k = Degree; k > 0; k--)
        {
            derivative[k - 1] = derivative[k + 1] + (2 * k * _coefficients[k]);
        }

        derivative[0] /= 2;

        double slopeOfU = 2 / (Upper - Lower);
        for (int k = 0; k < derivative.Length; k++)
        {
            derivative[k] *= slopeOfU;
        }

        return new ChebyshevSeries(Lower, Upper, derivative.AsSpan(0, Degree));
    }

    /// <summary>
    /// All roots strictly inside the interval, in ascending order. A root where the curve only touches zero may be
    /// missed.
    /// </summary>
    /// <remarks>
    /// The interval is halved until the coefficients show that a part has no root, or that the curve only rises or only falls there
    /// and so has one root at most. If a part is still undecided after some halvings, two roots or more lie close together, and
    /// <see cref="PlacesToDivide"/> decides.
    /// </remarks>
    public IReadOnlyList<double> Roots()
    {
        const int MaximumHalvings = 10;
        var roots = new List<double>();
        AddRootsIn(this, MaximumHalvings, roots);
        return roots;
    }

    /// <param name="part">This polynomial on a part of the interval.</param>
    /// <param name="halvingsLeft">How often the part may still be halved.</param>
    /// <param name="roots">The roots found so far.</param>
    private void AddRootsIn(ChebyshevSeries part, int halvingsLeft, List<double> roots)
    {
        // The coefficients of a part are rounded. If they show no root, there must be none in the values of this series either.
        const double Rounding = 1e-14;
        bool isZeroEverywhere = !(SumOfSizes(part._coefficients) > 0);
        if (isZeroEverywhere || part.IsClearlyWithoutRoot(Rounding * SumOfSizes(_coefficients)))
        {
            return;
        }

        if (halvingsLeft > 0 && !part.Derivative().IsClearlyWithoutRoot(margin: 0))
        {
            (ChebyshevSeries lowerHalf, ChebyshevSeries upperHalf) = part.Halves();
            AddRootsIn(lowerHalf, halvingsLeft - 1, roots);
            AddRootsIn(upperHalf, halvingsLeft - 1, roots);
            return;
        }

        double[] ends = [part.Lower, .. halvingsLeft > 0 ? [] : part.PlacesToDivide(), part.Upper];
        for (int i = 1; i < ends.Length; i++)
        {
            RootResult result = BracketedRoot.Brent(At, ends[i - 1], ends[i], DoublePrecision.MachineEpsilon * (Upper - Lower));
            if (result.Found && result.Root > Lower && result.Root < Upper && !roots.Contains(result.Root))
            {
                roots.Add(result.Root);
            }
        }
    }

    /// <summary>
    /// All extrema. Between two neighbouring ones a function is monotonic and has at most one root. They are the roots of the
    /// derivative, which has one degree less, so the method calls itself until nothing is left to divide. That is thorough but
    /// slow.
    /// </summary>
    private List<double> PlacesToDivide()
    {
        var places = new List<double>();
        if (Degree <= 1)
        {
            return places;
        }

        ChebyshevSeries slope = Derivative();
        double[] ends = [Lower, .. slope.PlacesToDivide(), Upper];
        for (int i = 1; i < ends.Length; i++)
        {
            RootResult result = BracketedRoot.Brent(slope.At, ends[i - 1], ends[i], DoublePrecision.MachineEpsilon * (Upper - Lower));
            if (result.Found && result.Root > ends[i - 1] && result.Root < Upper)
            {
                places.Add(result.Root);
            }
        }

        return places;
    }

    /// <summary>The same polynomial on both halves of the interval.</summary>
    private (ChebyshevSeries Lower, ChebyshevSeries Upper) Halves()
    {
        double middle = Lower + (Upper - Lower) / 2;
        return (new ChebyshevSeries(Lower, middle, HalfOf(_coefficients, side: -1)),
            new ChebyshevSeries(middle, Upper, HalfOf(_coefficients, side: 1)));
    }

    /// <summary>
    /// The coefficients of p((u + side) / 2) for a polynomial p(u). This is Clenshaw's recurrence as in <see cref="At"/>, but with
    /// a whole polynomial of u in the place of a number.
    /// </summary>
    private static ReadOnlySpan<double> HalfOf(double[] coefficients, int side)
    {
        // One spare zero at the end of both.
        var next = new double[coefficients.Length + 1];
        var afterNext = new double[coefficients.Length + 1];
        for (int k = coefficients.Length - 1; k >= 0; k--)
        {
            // next is multiplied by u + side. For that, 2u·T0 = 2·T1 and 2u·Tj = T(j-1) + T(j+1). The last step
            // of the recurrence has half the factor.
            double factor = k == 0 ? 0.25 : 0.5;
            double below = 0;
            for (int j = 0; j < coefficients.Length - k; j++)
            {
                double timesTwoU = below + next[j + 1];
                below = j == 0 ? 2 * next[0] : next[j];
                afterNext[j] = factor * (2 * side * next[j] + timesTwoU) - afterNext[j];
            }

            afterNext[0] += coefficients[k];
            (next, afterNext) = (afterNext, next);
        }

        return next.AsSpan(0, coefficients.Length);
    }

    /// <summary>
    /// No Chebyshev polynomial exceeds 1 on the interval, so a first coefficient larger than all others together
    /// keeps the sum away from zero. This cheap test settles most cases.
    /// </summary>
    /// <param name="margin">How far from zero the sum must stay at least.</param>
    private bool IsClearlyWithoutRoot(double margin) =>
        Math.Abs(_coefficients[0]) > SumOfSizes(_coefficients.AsSpan(1)) + margin;

    private static double SumOfSizes(ReadOnlySpan<double> coefficients)
    {
        double sum = 0;
        foreach (double coefficient in coefficients)
        {
            sum += Math.Abs(coefficient);
        }

        return sum;
    }
}
