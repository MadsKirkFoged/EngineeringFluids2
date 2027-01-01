using System.Collections.Immutable;

namespace CoolPropSharp.Data;

/// <summary>A model for the viscosity in Pa·s.</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
internal abstract record ViscosityData(string Reference);

/// <summary>A model whose equations and coefficients are in the program, not in the file.</summary>
internal sealed record BuiltInViscosityData(string Reference, string ModelName) : ViscosityData(Reference);

/// <summary>Extended corresponding states: the viscosity of a reference fluid at a corresponding state.</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
/// <param name="ReferenceFluid">Name of the reference fluid.</param>
/// <param name="ShapeFactor">Correction of the density.</param>
internal sealed record CorrespondingStatesViscosityData(
    string Reference, string ReferenceFluid, ShapeFactorData ShapeFactor) : ViscosityData(Reference)
{
    /// <summary>
    /// The models of the reference fluid that <see cref="ShapeFactor"/> was fitted with, or null when they are those of its data
    /// file.
    /// </summary>
    public TransportData? ReferenceModels { get; init; }

    /// <summary>
    /// Whether the simple rule of corresponding states holds for gases and is blended with the exact conditions. The coefficients of
    /// CoolProp are used as CoolProp does it.
    /// </summary>
    public bool BlendsGasRule { get; init; }
}

/// <summary>Viscosity as a universal function of the residual entropy ("rhosr-CS" in the files).</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
/// <param name="C">Factor of the residual contribution.</param>
/// <param name="Liquid">Cubic polynomial for liquid-like states, lowest power first.</param>
/// <param name="Vapour">Cubic polynomial for gas-like states, lowest power first.</param>
/// <param name="CriticalResidualEntropyDensity">rho·s_residual at the critical point in J/(m³·K).</param>
/// <param name="Crossover">Reduced residual entropy where one polynomial takes over from the other.</param>
internal sealed record ResidualEntropyViscosityData(
    string Reference,
    double C,
    ImmutableArray<double> Liquid,
    ImmutableArray<double> Vapour,
    double CriticalResidualEntropyDensity,
    double Crossover) : ViscosityData(Reference);

/// <summary>The predictive method of Chung et al., Ind. Eng. Chem. Res. 27 (1988) 671.</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
/// <param name="CriticalDensity">In mol/m³.</param>
/// <param name="CriticalTemperature">In K.</param>
/// <param name="MolarMass">In kg/mol.</param>
/// <param name="DipoleMoment">In debye.</param>
/// <param name="AcentricFactor">Acentric factor.</param>
internal sealed record ChungViscosityData(
    string Reference,
    double CriticalDensity,
    double CriticalTemperature,
    double MolarMass,
    double DipoleMoment,
    double AcentricFactor) : ViscosityData(Reference);

/// <summary>The usual form: the sum of three separate contributions.</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
/// <param name="Dilute">Viscosity in the limit of zero density.</param>
/// <param name="InitialDensity">Contribution linear in density, or null when there is none.</param>
/// <param name="HigherOrder">Contribution at higher densities.</param>
internal sealed record StagedViscosityData(
    string Reference,
    DiluteViscosityData Dilute,
    InitialDensityViscosityData? InitialDensity,
    HigherOrderViscosityData HigherOrder) : ViscosityData(Reference);

// ---- Viscosity in the limit of zero density. T* = T / (epsilon/k), sigma in nm, M in g/mol. ----

/// <summary>Viscosity in the limit of zero density.</summary>
internal abstract record DiluteViscosityData;

/// <summary>A contribution whose equations are in the program.</summary>
internal sealed record BuiltInDiluteViscosityData(string ModelName) : DiluteViscosityData;

/// <summary>A contribution written as a formula.</summary>
internal sealed record FormulaDiluteViscosityData(FormulaData Formula) : DiluteViscosityData;

/// <summary>Kinetic theory with the collision integral of Neufeld et al. (1972); it needs no coefficients.</summary>
internal sealed record KineticTheoryDiluteViscosityData : DiluteViscosityData;

/// <summary>C·sqrt(M·T) / (sigma²·exp(sum of a·(ln T*)^t)).</summary>
/// <param name="Rows">The factors a and exponents t.</param>
/// <param name="MolarMass">In kg/mol.</param>
/// <param name="C">Factor of the correlation.</param>
internal sealed record CollisionIntegralDiluteViscosityData(
    ImmutableArray<PowerCoefficients> Rows, double MolarMass, double C) : DiluteViscosityData;

/// <summary>C·sqrt(T) / (sum of a·(T/ReducingTemperature)^t).</summary>
internal sealed record CollisionIntegralPowersDiluteViscosityData(
    ImmutableArray<PowerCoefficients> Rows, double ReducingTemperature, double C) : DiluteViscosityData;

/// <summary>Sum of a·(T/ReducingTemperature)^t; the reducing temperature is 1 K for plain powers of T.</summary>
internal sealed record PowersDiluteViscosityData(
    ImmutableArray<PowerCoefficients> Rows, double ReducingTemperature) : DiluteViscosityData;

// ---- Contribution linear in density. ----

/// <summary>Contribution to the viscosity that is linear, or nearly linear, in density.</summary>
internal abstract record InitialDensityViscosityData;

/// <summary>A contribution written as a formula. The formula gives the contribution in Pa·s.</summary>
internal sealed record FormulaInitialDensityViscosityData(FormulaData Formula) : InitialDensityViscosityData;

/// <summary>
/// The theory of Rainwater and Friend: dilute viscosity · rho · B with
/// B = N_A·sigma³·(sum of b·T*^t).
/// </summary>
internal sealed record RainwaterFriendViscosityData(ImmutableArray<PowerCoefficients> Rows)
    : InitialDensityViscosityData;

/// <summary>Sum of n·(rho/ReducingDensity)^d·(ReducingTemperature/T)^t.</summary>
internal sealed record EmpiricalInitialDensityViscosityData(
    ImmutableArray<DensityTemperatureCoefficients> Rows, double ReducingTemperature, double ReducingDensity)
    : InitialDensityViscosityData;

/// <summary>One summand n·delta^d·tau^t.</summary>
internal readonly record struct DensityTemperatureCoefficients(double N, double D, double T);

// ---- Contribution at higher densities. ----

/// <summary>Contribution to the viscosity at higher densities.</summary>
internal abstract record HigherOrderViscosityData;

/// <summary>A contribution whose equations are in the program.</summary>
internal sealed record BuiltInHigherOrderViscosityData(string ModelName) : HigherOrderViscosityData;

/// <summary>A contribution written as a formula.</summary>
internal sealed record FormulaHigherOrderViscosityData(FormulaData Formula) : HigherOrderViscosityData;

/// <summary>
/// The modified Batschinski-Hildebrand form. With delta = rho/ReducingDensity and tau = ReducingTemperature/T it is
/// sum of a·delta^d·tau^t·exp(gamma·delta^l) + (sum of f·delta^d·tau^t)·(1/(delta0 - delta) - 1/delta0), where
/// delta0 = (sum of g·tau^h) / (sum of p·tau^q).
/// </summary>
/// <param name="ReducingTemperature">In K.</param>
/// <param name="ReducingDensity">In mol/m³.</param>
/// <param name="Polynomial">Coefficients of the first sum. Its gamma has a plus sign in the exponent.</param>
/// <param name="FreeVolume">The factors f and exponents of the second sum.</param>
/// <param name="CloseDensityNumerator">The factors g and exponents h.</param>
/// <param name="CloseDensityDenominator">The factors p and exponents q.</param>
internal sealed record BatschinskiHildebrandViscosityData(
    double ReducingTemperature,
    double ReducingDensity,
    ImmutableArray<DampedPolynomialCoefficients> Polynomial,
    ImmutableArray<DensityTemperatureCoefficients> FreeVolume,
    ImmutableArray<PowerCoefficients> CloseDensityNumerator,
    ImmutableArray<PowerCoefficients> CloseDensityDenominator) : HigherOrderViscosityData;

/// <summary>One summand a·delta^d·tau^t with an exponential factor in gamma·delta^l.</summary>
internal readonly record struct DampedPolynomialCoefficients(double A, double D, double T, double Gamma, double L);

/// <summary>
/// The friction theory of Quinones-Cisneros and Deiters: a polynomial in the attractive pressure p_a, the repulsive
/// pressure p_r, the ideal pressure p_id and their difference Δp = p_r - p_id, all in bar.
/// </summary>
/// <param name="ReducingTemperature">In K.</param>
/// <param name="C1">Constant in psi1 = exp(tau) - C1.</param>
/// <param name="C2">Constant in psi2 = exp(tau²) - C2.</param>
/// <param name="Ideal">Coefficient of p_id.</param>
/// <param name="Attractive">Coefficient of p_a.</param>
/// <param name="Repulsive">Coefficient of Δp.</param>
/// <param name="AttractiveSquared">Coefficient of p_a².</param>
/// <param name="RepulsiveSquared">Coefficient of p_r², or null.</param>
/// <param name="DifferenceSquared">Coefficient of Δp², or null. A fluid has either this or the previous one.</param>
/// <param name="IdealSquared">Coefficient of p_id², or null.</param>
/// <param name="RepulsiveCubed">Coefficient of p_r³, or null.</param>
/// <param name="AttractiveCubed">Coefficient of p_a³, or null.</param>
internal sealed record FrictionTheoryViscosityData(
    double ReducingTemperature,
    double C1,
    double C2,
    FrictionCoefficient Ideal,
    FrictionCoefficient Attractive,
    FrictionCoefficient Repulsive,
    FrictionCoefficient AttractiveSquared,
    FrictionCoefficient? RepulsiveSquared,
    FrictionCoefficient? DifferenceSquared,
    FrictionCoefficient? IdealSquared,
    FrictionCoefficient? RepulsiveCubed,
    FrictionCoefficient? AttractiveCubed) : HigherOrderViscosityData;

/// <summary>A friction coefficient (A0 + A1·psi1 + A2·psi2)·tau^Exponent.</summary>
internal sealed record FrictionCoefficient(double A0, double A1, double A2, double Exponent);
