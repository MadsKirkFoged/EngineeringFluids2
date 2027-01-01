using CoolPropSharp.Cubics;

namespace CoolPropSharp;

/// <summary>
/// How the attraction between the molecules decreases with temperature: the function alpha in a(T) = a(Tc)·alpha(T/Tc).
/// </summary>
/// <remarks>
/// It decides about vapour pressures and energies. The usual function needs only the acentric factor. The others have
/// constants that were fitted to one fluid.
/// </remarks>
public abstract record CubicAttraction
{
    private protected CubicAttraction()
    {
    }

    /// <summary>
    /// The square root of alpha. The equation for mixtures needs it, and it has the simpler formula.
    /// </summary>
    /// <param name="reducedTemperature">T/Tc.</param>
    /// <param name="soaveSlope">The slope that the equation of state has for this fluid.</param>
    /// <remarks>
    /// The root is negative at very high temperatures, far beyond the use of the equations. The original takes the absolute
    /// value there.
    /// </remarks>
    internal PowerSeries RootAt(PowerSeries reducedTemperature, double soaveSlope)
    {
        PowerSeries root = SignedRootAt(reducedTemperature, soaveSlope);
        return root.Value < 0 ? -root : root;
    }

    private protected abstract PowerSeries SignedRootAt(PowerSeries reducedTemperature, double soaveSlope);
}

/// <summary>Soave's function (1 + m·(1 - √(T/Tc)))². The slope m follows from the acentric factor.</summary>
public sealed record SoaveAttraction : CubicAttraction
{
    private protected override PowerSeries SignedRootAt(PowerSeries reducedTemperature, double soaveSlope) =>
        1 + soaveSlope * (1 - reducedTemperature.SquareRoot());
}

/// <summary>
/// The function (1 + c1·d + c2·d² + c3·d³)² with d = 1 - √(T/Tc): P. M. Mathias and T. W. Copeman, Fluid Phase Equilib. 13
/// (1983) 91.
/// </summary>
/// <param name="C1">First constant.</param>
/// <param name="C2">Second constant.</param>
/// <param name="C3">Third constant.</param>
public sealed record MathiasCopemanAttraction(double C1, double C2, double C3) : CubicAttraction
{
    private protected override PowerSeries SignedRootAt(PowerSeries reducedTemperature, double soaveSlope)
    {
        PowerSeries d = 1 - reducedTemperature.SquareRoot();
        return 1 + d * (C1 + d * (C2 + C3 * d));
    }
}

/// <summary>
/// The function (T/Tc)^(N·(M-1))·exp(L·(1 - (T/Tc)^(M·N))): C. H. Twu, D. Bluck, J. R. Cunningham and J. E. Coon, Fluid Phase
/// Equilib. 69 (1991) 33.
/// </summary>
/// <param name="L">First constant.</param>
/// <param name="M">Second constant.</param>
/// <param name="N">Third constant.</param>
public sealed record TwuAttraction(double L, double M, double N) : CubicAttraction
{
    private protected override PowerSeries SignedRootAt(PowerSeries reducedTemperature, double soaveSlope) =>
        reducedTemperature.Power(N * (M - 1) / 2) * (L / 2 * (1 - reducedTemperature.Power(M * N))).Exp();
}
