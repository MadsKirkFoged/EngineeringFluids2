namespace FluidFiles;

/// <summary>
/// A number with about 31 digits, stored as the sum of two doubles. Next to the critical point the densities of liquid and vapour
/// follow from differences that are smaller than the last digit of a double.
/// </summary>
/// <remarks>The algorithms are those of T. J. Dekker, Numer. Math. 18 (1971) 224.</remarks>
internal readonly record struct DoubleDouble(double High, double Low)
{
    private static readonly DoubleDouble s_ln2 = new(0.6931471805599453, 2.3190468138462996e-17);

    public static implicit operator DoubleDouble(double value) => new(value, 0);

    public static explicit operator double(DoubleDouble value) => value.High + value.Low;

    public static DoubleDouble operator +(DoubleDouble a, DoubleDouble b)
    {
        double sum = a.High + b.High;
        double part = sum - a.High;
        double error = a.High - (sum - part) + (b.High - part);
        return Normalised(sum, error + a.Low + b.Low);
    }

    public static DoubleDouble operator -(DoubleDouble a) => new(-a.High, -a.Low);

    public static DoubleDouble operator -(DoubleDouble a, DoubleDouble b) => a + -b;

    public static DoubleDouble operator *(DoubleDouble a, DoubleDouble b)
    {
        double product = a.High * b.High;
        double error = Math.FusedMultiplyAdd(a.High, b.High, -product);
        return Normalised(product, error + a.High * b.Low + a.Low * b.High);
    }

    public static DoubleDouble operator /(DoubleDouble a, DoubleDouble b)
    {
        double first = a.High / b.High;
        DoubleDouble rest = a - first * b;
        double second = rest.High / b.High;
        rest -= second * b;
        return Normalised(first, second) + rest.High / b.High;
    }

    public static bool operator <(DoubleDouble a, DoubleDouble b) => (a - b).High < 0;

    public static bool operator >(DoubleDouble a, DoubleDouble b) => (a - b).High > 0;

    public static DoubleDouble Exp(DoubleDouble value)
    {
        const int Halvings = 9;
        const int Terms = 9;
        double doublings = Math.Round(value.High / s_ln2.High);
        DoubleDouble small = (value - doublings * s_ln2) * Math.ScaleB(1, -Halvings);

        // The series is that of exp(x) - 1, which keeps its digits while it is squared.
        DoubleDouble term = small;
        DoubleDouble result = small;
        for (int i = 2; i <= Terms; i++)
        {
            term = term * small / i;
            result += term;
        }

        for (int i = 0; i < Halvings; i++)
        {
            result = 2 * result + result * result;
        }

        result += 1;
        return new DoubleDouble(Math.ScaleB(result.High, (int)doublings), Math.ScaleB(result.Low, (int)doublings));
    }

    public static DoubleDouble Log(DoubleDouble value)
    {
        DoubleDouble result = Math.Log(value.High);
        for (int i = 0; i < 2; i++)
        {
            result += value * Exp(-result) - 1; // Newton's method for exp(x) = value.
        }

        return result;
    }

    public static DoubleDouble Pow(DoubleDouble value, double exponent) =>
        exponent == 0 ? 1 : Exp(exponent * Log(value));

    private static DoubleDouble Normalised(double high, double low)
    {
        double sum = high + low;
        return new DoubleDouble(sum, low - (sum - high));
    }
}
