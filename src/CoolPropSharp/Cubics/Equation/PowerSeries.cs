namespace CoolPropSharp.Cubics;

/// <summary>
/// The Taylor series of a function of one variable around the current state, up to order four:
/// c0 + c1·Δx + c2·Δx² + c3·Δx³ + c4·Δx⁴.
/// </summary>
/// <remarks>
/// <para>
/// Adding and multiplying series gives the series of the sum and the product. So a formula can be written down as it is
/// published, and all its derivatives follow. In a cubic equation, temperature and density appear in different factors, so
/// one variable at a time is enough. <see cref="Helmholtz.TaylorSeries"/> does the same for two variables.
/// </para>
/// <para>The coefficient of order k is the derivative of order k, divided by k!.</para>
/// </remarks>
internal readonly struct PowerSeries(double c0, double c1 = 0, double c2 = 0, double c3 = 0, double c4 = 0)
{
    private readonly double _c0 = c0;
    private readonly double _c1 = c1;
    private readonly double _c2 = c2;
    private readonly double _c3 = c3;
    private readonly double _c4 = c4;

    /// <summary>The value of the function at the current state.</summary>
    public double Value => _c0;

    /// <summary>The variable itself, x = value + Δx.</summary>
    public static PowerSeries Variable(double value) => new(value, 1);

    /// <summary>A function that does not depend on the variable.</summary>
    public static PowerSeries Constant(double value) => new(value);

    public static PowerSeries operator +(in PowerSeries a, in PowerSeries b) =>
        new(a._c0 + b._c0, a._c1 + b._c1, a._c2 + b._c2, a._c3 + b._c3, a._c4 + b._c4);

    public static PowerSeries operator +(double constant, in PowerSeries a) =>
        new(constant + a._c0, a._c1, a._c2, a._c3, a._c4);

    public static PowerSeries operator -(in PowerSeries a) => -1 * a;

    public static PowerSeries operator -(in PowerSeries a, in PowerSeries b) =>
        new(a._c0 - b._c0, a._c1 - b._c1, a._c2 - b._c2, a._c3 - b._c3, a._c4 - b._c4);

    public static PowerSeries operator -(double constant, in PowerSeries a) => constant + -1 * a;

    public static PowerSeries operator *(double factor, in PowerSeries a) =>
        new(factor * a._c0, factor * a._c1, factor * a._c2, factor * a._c3, factor * a._c4);

    public static PowerSeries operator *(in PowerSeries a, in PowerSeries b) => new(
        a._c0 * b._c0,
        a._c0 * b._c1 + a._c1 * b._c0,
        a._c0 * b._c2 + a._c1 * b._c1 + a._c2 * b._c0,
        a._c0 * b._c3 + a._c1 * b._c2 + a._c2 * b._c1 + a._c3 * b._c0,
        a._c0 * b._c4 + a._c1 * b._c3 + a._c2 * b._c2 + a._c3 * b._c1 + a._c4 * b._c0);

    /// <summary>The derivative of the given order at the current state.</summary>
    /// <param name="order">From 0 to 4.</param>
    public double Derivative(int order) => order switch
    {
        0 => _c0,
        1 => _c1,
        2 => 2 * _c2,
        3 => 6 * _c3,
        4 => 24 * _c4,
        _ => throw new ArgumentOutOfRangeException(nameof(order)),
    };

    /// <summary>The series of this function raised to a constant power.</summary>
    public PowerSeries Power(double exponent) => Power(exponent, Math.Pow(Value, exponent));

    /// <summary>The series of the square root. It is a power as well, but this is faster.</summary>
    public PowerSeries SquareRoot() => Power(0.5, Math.Sqrt(Value));

    /// <summary>The series of 1 / f.</summary>
    public PowerSeries Reciprocal() => Power(-1, 1 / Value);

    /// <summary>
    /// The series of the natural logarithm of this function. A negative value has none, and then no coefficient is a number.
    /// </summary>
    public PowerSeries Log()
    {
        double inverse = Value > 0 ? 1 / Value : double.NaN;
        double square = inverse * inverse;
        return Apply(Math.Log(Value), inverse, -square, 2 * square * inverse, -6 * square * square);
    }

    /// <summary>
    /// The series of ln(1 + factor·x). For this simple function the coefficients are known: with q = factor / (1 + factor·x)
    /// they are q, -q²/2, q³/3 and -q⁴/4.
    /// </summary>
    /// <param name="factor">A constant. The logarithm only exists where 1 + factor·x is positive.</param>
    /// <param name="x">The value of the variable itself.</param>
    public static PowerSeries LogOfOnePlus(double factor, double x)
    {
        double sum = 1 + factor * x;
        double q = sum > 0 ? factor / sum : double.NaN;
        double square = q * q;
        return new PowerSeries(double.LogP1(factor * x), q, -square / 2, square * q / 3, -square * square / 4);
    }

    /// <summary>
    /// The series of x / (1 + factor·x), also in closed form: with r = 1 / (1 + factor·x), the coefficient of order k is
    /// (-factor)^(k-1)·r^(k+1).
    /// </summary>
    /// <param name="factor">A constant.</param>
    /// <param name="x">The value of the variable itself.</param>
    public static PowerSeries RatioToOnePlus(double factor, double x)
    {
        double r = 1 / (1 + factor * x);
        double step = -factor * r;
        double first = r * r;
        double second = first * step;
        double third = second * step;
        return new PowerSeries(x * r, first, second, third, third * step);
    }

    /// <summary>The series of e raised to this function.</summary>
    public PowerSeries Exp()
    {
        double value = Math.Exp(Value);
        return Apply(value, value, value, value, value);
    }

    /// <param name="exponent">The exponent.</param>
    /// <param name="value">The value of this function raised to it.</param>
    private PowerSeries Power(double exponent, double value)
    {
        double first = value * exponent / Value;
        double second = first * (exponent - 1) / Value;
        double third = second * (exponent - 2) / Value;
        double fourth = third * (exponent - 3) / Value;
        return Apply(value, first, second, third, fourth);
    }

    /// <summary>
    /// The series of f(g), where g is this series and f is known by its value and derivatives at <see cref="Value"/>.
    /// </summary>
    private PowerSeries Apply(double value, double first, double second, double third, double fourth)
    {
        var change = new PowerSeries(0, _c1, _c2, _c3, _c4);

        // Taylor's formula f + f'·change + f''·change²/2 + ..., in the nested form of Horner.
        PowerSeries result = third / 6 + fourth / 24 * change;
        result = second / 2 + result * change;
        result = first + result * change;
        return value + result * change;
    }
}
