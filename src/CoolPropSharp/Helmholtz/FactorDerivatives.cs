using System.Numerics;
using System.Runtime.CompilerServices;

namespace CoolPropSharp.Helmholtz;

/// <summary>The first four derivatives of several functions of x at once.</summary>
/// <remarks>
/// <para>
/// The k-th derivative is stored multiplied by x^k. The powers of x then cancel almost everywhere: the derivatives of x^l, for
/// example, become l·x^l, l·(l-1)·x^l, and so on.
/// </para>
/// <para>
/// There are two kinds. Derivatives of an exponent u can be added. Those of a factor F = x^p·exp(u) are also divided by F, so they
/// cannot. <see cref="OfExponentialTimesPower"/> leads from the first kind to the second.
/// </para>
/// <para>
/// A <see cref="Vector{T}"/> holds one number for each function, usually four of them. The processor calculates with all of them
/// at once.
/// </para>
/// <para>
/// The methods are inlined, and the values of the functions are kept apart, for a reason: the compiler holds a structure in
/// registers only if it has no more than four fields, and it leaves out the derivatives that the caller does not use. This
/// halves the time of every calculation of a pressure.
/// </para>
/// </remarks>
internal readonly record struct FactorDerivatives(
    Vector<double> First, Vector<double> Second, Vector<double> Third, Vector<double> Fourth)
{
    /// <summary>The derivatives of u = c·x^l.</summary>
    /// <param name="value">u.</param>
    /// <param name="l">The exponent.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FactorDerivatives OfPower(Vector<double> value, Vector<double> l)
    {
        Vector<double> first = value * l;
        Vector<double> second = first * (l - Vector.Create(1.0));
        Vector<double> third = second * (l - Vector.Create(2.0));
        Vector<double> fourth = third * (l - Vector.Create(3.0));
        return new FactorDerivatives(first, second, third, fourth);
    }

    /// <summary>The derivatives of u = -strength·(x - centre)², the exponent of a Gaussian bell curve.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FactorDerivatives OfBellExponent(double x, Vector<double> strength, Vector<double> centre)
    {
        Vector<double> slope = -2 * x * strength;
        return new FactorDerivatives(
            First: slope * (Vector.Create(x) - centre),
            Second: slope * x,
            Third: Vector<double>.Zero,
            Fourth: Vector<double>.Zero);
    }

    /// <summary>The derivatives of u = 1 / (lowest + strength·(x - centre)²), which only the ammonia equation uses.</summary>
    /// <param name="x">The variable.</param>
    /// <param name="value">u.</param>
    /// <param name="strength">See <see cref="Parabola"/>.</param>
    /// <param name="centre">See <see cref="Parabola"/>.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FactorDerivatives OfReciprocalParabola(
        double x, Vector<double> value, Vector<double> strength, Vector<double> centre)
    {
        // Derivatives of the parabola, relative to its value and multiplied by x and x².
        Vector<double> slope = 2 * x * strength * (Vector.Create(x) - centre) * value;
        Vector<double> curvature = 2 * x * x * strength * value;

        Vector<double> slope2 = slope * slope;
        return new FactorDerivatives(
            First: -value * slope,
            Second: value * (2 * slope2 - curvature),
            Third: 6 * value * slope * (curvature - slope2),
            Fourth: 6 * value * (curvature * curvature - 6 * slope2 * curvature + 4 * slope2 * slope2));
    }

    /// <summary>
    /// The derivatives of F = x^p·exp(u), each divided by F, where this object has the derivatives of u.
    /// </summary>
    /// <remarks>
    /// The power x^p and the exponential are differentiated separately and combined with the product rule. Treating x^p as
    /// exp(p·ln x) would be shorter, but then 1 - 1 has to cancel for p = 1. That ruins the second derivative at very low
    /// density, from which the third virial coefficient is calculated.
    /// </remarks>
    /// <param name="p">The powers of x.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FactorDerivatives OfExponentialTimesPower(Vector<double> p)
    {
        // Derivatives of x^p: p, p·(p-1), ...
        Vector<double> p1 = p;
        Vector<double> p2 = p1 * (p - Vector.Create(1.0));
        Vector<double> p3 = p2 * (p - Vector.Create(2.0));
        Vector<double> p4 = p3 * (p - Vector.Create(3.0));

        // Derivatives of exp(u), by repeated use of the chain rule.
        Vector<double> e1 = First;
        Vector<double> square = e1 * e1;
        Vector<double> e2 = square + Second;
        Vector<double> e3 = e1 * (square + 3 * Second) + Third;
        Vector<double> e4 = e1 * (e1 * (square + 6 * Second) + 4 * Third) + 3 * Second * Second + Fourth;

        // Product rule.
        return new FactorDerivatives(
            First: p1 + e1,
            Second: p2 + 2 * p1 * e1 + e2,
            Third: p3 + 3 * p2 * e1 + 3 * p1 * e2 + e3,
            Fourth: p4 + 4 * p3 * e1 + 6 * p2 * e2 + 4 * p1 * e3 + e4);
    }

    /// <summary>The derivatives of the sum of two exponents.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FactorDerivatives operator +(FactorDerivatives a, FactorDerivatives b) =>
        new(a.First + b.First, a.Second + b.Second, a.Third + b.Third, a.Fourth + b.Fourth);
}
