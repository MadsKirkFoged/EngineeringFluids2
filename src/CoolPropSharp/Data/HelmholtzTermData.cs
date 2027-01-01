using System.Collections.Immutable;

namespace CoolPropSharp.Data;

/// <summary>
/// The coefficients of one term of the Helmholtz energy. The formula belongs to the class of the same name in the
/// <c>Helmholtz</c> folder.
/// </summary>
internal abstract record HelmholtzTermData;

/// <summary>One summand factor·x^exponent.</summary>
internal readonly record struct PowerCoefficients(double Factor, double Exponent);

// ---- Residual terms ----

/// <summary>Coefficients of n·delta^d·tau^t·exp(-c·delta^l - omega·tau^m).</summary>
internal sealed record ExponentialTermData(ImmutableArray<ExponentialCoefficients> Rows) : HelmholtzTermData;

/// <summary>One summand of <see cref="ExponentialTermData"/>.</summary>
/// <remarks>
/// C = 0 and Omega = 0 mean that the exponential factor is absent. The data files express this by an exponent of
/// zero, which must not be read as exp(-c·delta^0) = exp(-c).
/// </remarks>
internal readonly record struct ExponentialCoefficients(
    double N, double D, double T, double C, double L, double Omega, double M)
{
    /// <summary>n·delta^d·tau^t·exp(-c·delta^l), without the exponential factor when l is zero.</summary>
    public static ExponentialCoefficients WithDensityDecay(double n, double d, double t, double l, double c = 1) =>
        new(n, d, t, C: l > 0 ? c : 0, l, Omega: 0, M: 0);

    /// <summary>
    /// n·delta^d·tau^t·exp(-c·delta^l - omega·tau^m), without the factor that belongs to a zero exponent.
    /// </summary>
    public static ExponentialCoefficients WithDoubleDecay(
        double n, double d, double t, double l, double m, double c = 1, double omega = 1) =>
        new(n, d, t, C: l > 0 ? c : 0, l, Omega: m != 0 ? omega : 0, m);
}

/// <summary>Coefficients of n·delta^d·tau^t·exp(-eta·(delta - epsilon)² - beta·(tau - gamma)²).</summary>
internal sealed record GaussianTermData(ImmutableArray<GaussianCoefficients> Rows) : HelmholtzTermData;

/// <summary>One summand of <see cref="GaussianTermData"/>.</summary>
internal readonly record struct GaussianCoefficients(
    double N, double D, double T, double Eta, double Epsilon, double Beta, double Gamma);

/// <summary>Coefficients of the critical-region terms of water and carbon dioxide.</summary>
internal sealed record NonAnalyticTermData(ImmutableArray<NonAnalyticCoefficients> Rows) : HelmholtzTermData;

/// <summary>
/// One summand of <see cref="NonAnalyticTermData"/>. The publications use a and A, b and B for different numbers.
/// </summary>
internal readonly record struct NonAnalyticCoefficients(
    double N, double SmallA, double SmallB, double Beta, double A, double B, double C, double D);

/// <summary>Coefficients of the special term of the ammonia equation.</summary>
internal sealed record GaoBTermData(ImmutableArray<GaoBCoefficients> Rows) : HelmholtzTermData;

/// <summary>One summand of <see cref="GaoBTermData"/>.</summary>
internal readonly record struct GaoBCoefficients(
    double N, double D, double T, double Eta, double Beta, double Gamma, double Epsilon, double B);

/// <summary>Parameters of the SAFT association term. All are dimensionless.</summary>
/// <param name="A">Factor that follows from the association scheme (a in the publication).</param>
/// <param name="M">Number of segments of the molecule.</param>
/// <param name="EnergyParameter">Association energy (epsilonbar).</param>
/// <param name="VolumeParameter">Volume of a segment (vbarn).</param>
/// <param name="BondingVolume">Bonding volume (kappabar).</param>
internal sealed record AssociatingTermData(
    double A, double M, double EnergyParameter, double VolumeParameter, double BondingVolume) : HelmholtzTermData;

// ---- Ideal-gas terms ----

/// <summary>Coefficients of ln delta + a1 + a2·tau.</summary>
internal sealed record LeadTermData(double A1, double A2) : HelmholtzTermData;

/// <summary>Coefficients of a1 + a2·tau, which sets the zero of enthalpy and entropy.</summary>
/// <param name="A1">Entropy part.</param>
/// <param name="A2">Enthalpy part.</param>
/// <param name="ReferenceState">Name of the reference state, such as "IIR" or "NBP". For information only.</param>
internal sealed record OffsetTermData(double A1, double A2, string ReferenceState) : HelmholtzTermData;

/// <summary>Coefficient of a·ln tau.</summary>
internal sealed record LogTauTermData(double A) : HelmholtzTermData;

/// <summary>Coefficients of n·tau^t.</summary>
internal sealed record PowerTermData(ImmutableArray<PowerCoefficients> Rows) : HelmholtzTermData;

/// <summary>Coefficients of n·ln(c + d·exp(theta·tau)).</summary>
internal sealed record PlanckEinsteinTermData(ImmutableArray<PlanckEinsteinCoefficients> Rows) : HelmholtzTermData;

/// <summary>One summand of <see cref="PlanckEinsteinTermData"/>.</summary>
internal readonly record struct PlanckEinsteinCoefficients(double N, double Theta, double C, double D)
{
    /// <summary>n·ln(1 - exp(-theta·tau)), the usual form for a molecular vibration.</summary>
    public static PlanckEinsteinCoefficients Vibration(double n, double theta) => new(n, -theta, C: 1, D: -1);
}

/// <summary>Coefficients of an ideal-gas heat capacity c_p/R = sum of c·T^t, with T in K.</summary>
/// <param name="Rows">The factors c and exponents t.</param>
/// <param name="CriticalTemperature">The temperature in K that gives T = CriticalTemperature / tau.</param>
/// <param name="ReferenceTemperature">Temperature in K at which the term adds nothing to enthalpy and entropy.</param>
internal sealed record HeatCapacityPolynomialData(
    ImmutableArray<PowerCoefficients> Rows, double CriticalTemperature, double ReferenceTemperature)
    : HelmholtzTermData;

/// <summary>Coefficients of n·ln|sinh(theta·Tc/T)| or -n·ln|cosh(theta·Tc/T)|.</summary>
internal sealed record HyperbolicTermData(
    bool IsSinh, ImmutableArray<HyperbolicCoefficients> Rows, double CriticalTemperature) : HelmholtzTermData;

/// <summary>One summand of <see cref="HyperbolicTermData"/>.</summary>
internal readonly record struct HyperbolicCoefficients(double N, double Theta);
