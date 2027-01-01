namespace CoolPropSharp.Helmholtz;

/// <summary>
/// One summand n·F(delta)·G(tau) of a Helmholtz energy. Nearly the whole residual part of every equation consists of such
/// products.
/// </summary>
/// <param name="N">The constant factor.</param>
/// <param name="OfDensity">The function F.</param>
/// <param name="OfTemperature">The function G.</param>
internal readonly record struct Summand(double N, DensityFactor OfDensity, TemperatureFactor OfTemperature);

/// <summary>
/// The part of a summand that depends on the density alone:
/// delta^d·exp(-c·delta^l - eta·(delta - epsilon)² - beta·(delta - gamma)).
/// </summary>
/// <remarks>
/// An exponential that is absent has a c, eta or beta of zero. Its other numbers are zero as well, so that equal functions
/// are recognised.
/// </remarks>
internal readonly record struct DensityFactor(
    double D, double C = 0, double L = 0, double Eta = 0, double Epsilon = 0, double Beta = 0, double Gamma = 0);

/// <summary>
/// The part of a summand that depends on the temperature alone:
/// tau^t·exp(-omega·tau^m - beta·(tau - gamma)² + 1 / (b + a·(tau - g)²)).
/// </summary>
/// <remarks>An exponential that is absent has an omega or beta of zero, or no parabola.</remarks>
/// <param name="T">Exponent of tau.</param>
/// <param name="Omega">Strength of the decay with a power of tau.</param>
/// <param name="M">The exponent in it.</param>
/// <param name="Beta">Strength of the bell curve.</param>
/// <param name="Gamma">Its centre.</param>
/// <param name="Parabola">The parabola b + a·(tau - g)², whose reciprocal only the ammonia equation uses.</param>
internal readonly record struct TemperatureFactor(
    double T, double Omega = 0, double M = 0, double Beta = 0, double Gamma = 0, Parabola? Parabola = null);

/// <summary>The function lowest + strength·(x - centre)².</summary>
internal readonly record struct Parabola(double Lowest, double Strength, double Centre)
{
    /// <summary>A parabola whose reciprocal is zero everywhere.</summary>
    public static readonly Parabola Infinite = new(double.PositiveInfinity, 0, 0);
}
