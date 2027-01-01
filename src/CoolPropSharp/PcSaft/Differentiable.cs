using System.Runtime.CompilerServices;

namespace CoolPropSharp.PcSaft;

/// <summary>
/// A number that knows its first and second derivative with respect to one variable that is chosen by the caller.
/// </summary>
/// <remarks>
/// <para>
/// Every operator applies the chain rule. A formula that is written once with this type therefore also gives its exact
/// derivatives, whatever the variable is: temperature, density or the amount of a component. No derivative has to be
/// worked out by hand. Most errors of the original PC-SAFT are in derivatives that were.
/// </para>
/// <para>
/// The method is known as automatic differentiation in forward mode: A. Griewank and A. Walther, Evaluating Derivatives
/// (2008), chapters 3 and 13.
/// </para>
/// </remarks>
/// <param name="value">The number itself.</param>
/// <param name="first">Its first derivative.</param>
/// <param name="second">Its second derivative.</param>
internal readonly struct Differentiable(double value, double first = 0, double second = 0)
{
    public double Value => value;

    public double First => first;

    public double Second => second;

    /// <summary>The variable itself: its derivative is 1.</summary>
    public static Differentiable Variable(double value) => new(value, first: 1);

    /// <summary>A plain number does not depend on the variable.</summary>
    public static implicit operator Differentiable(double constant) => new(constant);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Differentiable operator +(Differentiable a, Differentiable b) =>
        new(a.Value + b.Value, a.First + b.First, a.Second + b.Second);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Differentiable operator -(Differentiable a, Differentiable b) =>
        new(a.Value - b.Value, a.First - b.First, a.Second - b.Second);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Differentiable operator -(Differentiable a) => new(-a.Value, -a.First, -a.Second);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Differentiable operator *(Differentiable a, Differentiable b) => new(
        a.Value * b.Value,
        a.First * b.Value + a.Value * b.First,
        a.Second * b.Value + 2 * a.First * b.First + a.Value * b.Second);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Differentiable operator *(double a, Differentiable b) => new(a * b.Value, a * b.First, a * b.Second);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Differentiable operator *(Differentiable a, double b) => b * a;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Differentiable operator /(Differentiable a, double b) => new(a.Value / b, a.First / b, a.Second / b);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Differentiable operator /(Differentiable a, Differentiable b)
    {
        // From a = quotient * b, differentiated once and twice.
        double quotient = a.Value / b.Value;
        double first = (a.First - quotient * b.First) / b.Value;
        double second = (a.Second - 2 * first * b.First - quotient * b.Second) / b.Value;
        return new Differentiable(quotient, first, second);
    }

    public static Differentiable Exp(Differentiable x)
    {
        double value = Math.Exp(x.Value);
        return x.Chain(value, value, value);
    }

    public static Differentiable Log(Differentiable x) =>
        x.Chain(Math.Log(x.Value), 1 / x.Value, -1 / (x.Value * x.Value));

    /// <summary>Returns ln(1 + x) without losing digits when x is small, as it is in a dilute gas.</summary>
    public static Differentiable LogOnePlus(Differentiable x)
    {
        // W. Kahan: the rounding error of 1 + x cancels when it occurs in the logarithm and in the divisor.
        double rounded = 1 + x.Value;
        double value = rounded == 1 ? x.Value : Math.Log(rounded) * (x.Value / (rounded - 1));
        return x.Chain(value, 1 / rounded, -1 / (rounded * rounded));
    }

    public static Differentiable Sqrt(Differentiable x)
    {
        double value = Math.Sqrt(x.Value);
        return x.Chain(value, 0.5 / value, -0.25 / (value * x.Value));
    }

    public static Differentiable Square(Differentiable x) => x * x;

    public static Differentiable Cube(Differentiable x) => x * x * x;

    /// <summary>Returns the polynomial c0 + c1 x + c2 x² + ...</summary>
    public static Differentiable Polynomial(ReadOnlySpan<Differentiable> coefficients, Differentiable x)
    {
        Differentiable sum = 0;
        for (int power = coefficients.Length - 1; power >= 0; power--)
        {
            sum = sum * x + coefficients[power];
        }

        return sum;
    }

    /// <summary>The number with its derivatives, for example "2.5 (first derivative 1, second 0)".</summary>
    public override string ToString() => InvariantText.Of($"{Value} (first derivative {First}, second {Second})");

    /// <summary>The chain rule for a function f of this number, whose value and derivatives are given.</summary>
    private Differentiable Chain(double f, double firstOfF, double secondOfF) =>
        new(f, firstOfF * first, secondOfF * first * first + firstOfF * second);
}
