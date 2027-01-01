using System.Runtime.CompilerServices;

namespace CoolPropSharp.Helmholtz;

/// <summary>
/// The Taylor series of a function of delta and tau around the current state, up to total order four.
/// </summary>
/// <remarks>
/// Adding and multiplying series gives the series of the sum and the product, so a term with a complicated formula
/// can be written down as it stands in the publication and all its derivatives follow. This is slower than
/// <see cref="SummandTable"/> and is used only for the terms that are not a product of a function of delta and a
/// function of tau.
/// </remarks>
[InlineArray(CoefficientCount)]
internal struct TaylorSeries
{
    private const int CoefficientCount = 15;
    private const int MaximumOrder = 4;

    /// <summary>
    /// Coefficients sorted by total order. The coefficient of (Δdelta)^i·(Δtau)^j is the derivative divided by i!·j!.
    /// </summary>
    private double _firstCoefficient;

    /// <summary>The products of coefficients that make up a product of two series.</summary>
    private static readonly (byte Left, byte Right, byte Result)[] s_multiplications = ListMultiplications();

    /// <summary>The series of a function of delta alone, from its value and derivatives.</summary>
    public static TaylorSeries OfDelta(double value, double first, double second, double third, double fourth)
    {
        var series = new TaylorSeries();
        series[IndexOf(0, 0)] = value;
        series[IndexOf(1, 0)] = first;
        series[IndexOf(2, 0)] = second / 2;
        series[IndexOf(3, 0)] = third / 6;
        series[IndexOf(4, 0)] = fourth / 24;
        return series;
    }

    /// <summary>The series of a function of tau alone, from its value and derivatives.</summary>
    public static TaylorSeries OfTau(double value, double first, double second, double third, double fourth)
    {
        var series = new TaylorSeries();
        series[IndexOf(0, 0)] = value;
        series[IndexOf(0, 1)] = first;
        series[IndexOf(0, 2)] = second / 2;
        series[IndexOf(0, 3)] = third / 6;
        series[IndexOf(0, 4)] = fourth / 24;
        return series;
    }

    /// <summary>The value of the function at the current state.</summary>
    public readonly double Value => this[0];

    public static TaylorSeries operator +(in TaylorSeries a, in TaylorSeries b)
    {
        TaylorSeries sum = a;
        for (int k = 0; k < CoefficientCount; k++)
        {
            sum[k] += b[k];
        }

        return sum;
    }

    public static TaylorSeries operator *(in TaylorSeries a, in TaylorSeries b)
    {
        var product = new TaylorSeries();
        foreach ((byte left, byte right, byte result) in s_multiplications)
        {
            product[result] += a[left] * b[right];
        }

        return product;
    }

    /// <summary>
    /// The series of f(g), where g is this series and f is known by its value and derivatives at <see cref="Value"/>.
    /// </summary>
    public readonly TaylorSeries Apply(double value, double first, double second, double third, double fourth)
    {
        TaylorSeries change = this;
        change[0] = 0;

        // Taylor's formula f + f'·change + f''·change²/2 + ..., in the nested form of Horner.
        TaylorSeries result = change;
        for (int k = 0; k < CoefficientCount; k++)
        {
            result[k] *= fourth / 24;
        }

        result[0] = third / 6;
        result *= change;
        result[0] = second / 2;
        result *= change;
        result[0] = first;
        result *= change;
        result[0] = value;
        return result;
    }

    /// <summary>The series of this function raised to a constant power.</summary>
    public readonly TaylorSeries Power(double exponent)
    {
        double value = Math.Pow(Value, exponent);
        double first = value * exponent / Value;
        double second = first * (exponent - 1) / Value;
        double third = second * (exponent - 2) / Value;
        double fourth = third * (exponent - 3) / Value;
        return Apply(value, first, second, third, fourth);
    }

    /// <summary>Adds the function, multiplied by a constant, and its derivatives to a running total.</summary>
    public readonly void AddTo(ref HelmholtzDerivatives sum, double factor)
    {
        sum.Value += factor * this[IndexOf(0, 0)];

        sum.Delta += factor * this[IndexOf(1, 0)];
        sum.Tau += factor * this[IndexOf(0, 1)];

        sum.DeltaDelta += factor * 2 * this[IndexOf(2, 0)];
        sum.DeltaTau += factor * this[IndexOf(1, 1)];
        sum.TauTau += factor * 2 * this[IndexOf(0, 2)];

        sum.DeltaDeltaDelta += factor * 6 * this[IndexOf(3, 0)];
        sum.DeltaDeltaTau += factor * 2 * this[IndexOf(2, 1)];
        sum.DeltaTauTau += factor * 2 * this[IndexOf(1, 2)];
        sum.TauTauTau += factor * 6 * this[IndexOf(0, 3)];

        sum.DeltaDeltaDeltaDelta += factor * 24 * this[IndexOf(4, 0)];
        sum.DeltaDeltaDeltaTau += factor * 6 * this[IndexOf(3, 1)];
        sum.DeltaDeltaTauTau += factor * 4 * this[IndexOf(2, 2)];
        sum.DeltaTauTauTau += factor * 6 * this[IndexOf(1, 3)];
        sum.TauTauTauTau += factor * 24 * this[IndexOf(0, 4)];
    }

    /// <summary>Place of the coefficient with the given powers of delta and tau.</summary>
    private static int IndexOf(int deltaPower, int tauPower)
    {
        int order = deltaPower + tauPower;
        return order * (order + 1) / 2 + tauPower;
    }

    private static (byte Left, byte Right, byte Result)[] ListMultiplications()
    {
        var powers = (from order in Enumerable.Range(0, MaximumOrder + 1)
                      from tau in Enumerable.Range(0, order + 1)
                      select (Delta: order - tau, Tau: tau, Order: order)).ToArray();

        return (from left in powers
                from right in powers
                where left.Order + right.Order <= MaximumOrder
                select ((byte)IndexOf(left.Delta, left.Tau),
                        (byte)IndexOf(right.Delta, right.Tau),
                        (byte)IndexOf(left.Delta + right.Delta, left.Tau + right.Tau))).ToArray();
    }
}
