namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>A sum over all pairs of components, sum_i sum_j x_i·x_j·c_ij with symmetric coefficients c.</summary>
internal sealed class QuadraticForm
{
    private readonly double[] _coefficients;
    private readonly int _count;

    /// <param name="count">The number of components.</param>
    /// <param name="coefficient">Returns c_ij. It is asked for j not below i only.</param>
    public QuadraticForm(int count, Func<int, int, double> coefficient)
    {
        _count = count;
        _coefficients = new double[count * count];
        for (int i = 0; i < count; i++)
        {
            for (int j = i; j < count; j++)
            {
                _coefficients[i * count + j] = _coefficients[j * count + i] = coefficient(i, j);
            }
        }
    }

    public double ValueAt(ReadOnlySpan<double> x)
    {
        double sum = 0;
        for (int i = 0; i < _count; i++)
        {
            if (x[i] != 0)
            {
                sum += x[i] * RowTimes(i, x);
            }
        }

        return sum;
    }

    /// <summary>The derivative by one mole fraction, while all others stay the same.</summary>
    public double DerivativeAt(ReadOnlySpan<double> x, int component) => 2 * RowTimes(component, x);

    private double RowTimes(int i, ReadOnlySpan<double> x)
    {
        double sum = 0;
        ReadOnlySpan<double> row = _coefficients.AsSpan(i * _count, _count);
        for (int j = 0; j < row.Length; j++)
        {
            sum += row[j] * x[j];
        }

        return sum;
    }
}
