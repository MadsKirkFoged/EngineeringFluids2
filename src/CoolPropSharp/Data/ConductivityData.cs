using System.Collections.Immutable;

namespace CoolPropSharp.Data;

/// <summary>A model for the thermal conductivity in W/(m·K).</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
internal abstract record ConductivityData(string Reference);

/// <summary>A model whose equations and coefficients are in the program, not in the file.</summary>
internal sealed record BuiltInConductivityData(string Reference, string ModelName) : ConductivityData(Reference);

/// <summary>Extended corresponding states: the conductivity of a reference fluid at a corresponding state.</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
/// <param name="ReferenceFluid">Name of the reference fluid.</param>
/// <param name="ShapeFactor">Correction of the density.</param>
/// <param name="InternalRows">
/// The factors a and exponents t of f_int = sum of a·(T/InternalReducingTemperature)^t, the contribution of internal
/// degrees of freedom.
/// </param>
/// <param name="InternalReducingTemperature">In K.</param>
/// <param name="Critical">
/// Enhancement near the critical point. No file of CoolProp has it, so <see cref="OlchowySengersData.Default"/> applies there.
/// </param>
/// <param name="UnusedCutoffWaveNumber">
/// The cut-off wave number q_D in 1/m that some files of CoolProp give alone, or null. The original ignores it.
/// </param>
/// <param name="LennardJones">
/// The parameters that f_int was fitted with, or null for those of the viscosity model. R22 and R124 have a newer viscosity model with
/// other parameters: see 04-16.4 in docs/DIFFERENCES.md.
/// </param>
internal sealed record CorrespondingStatesConductivityData(
    string Reference,
    string ReferenceFluid,
    ShapeFactorData ShapeFactor,
    ImmutableArray<PowerCoefficients> InternalRows,
    double InternalReducingTemperature,
    CriticalConductivityData Critical,
    double? UnusedCutoffWaveNumber,
    LennardJonesData? LennardJones) : ConductivityData(Reference)
{
    /// <inheritdoc cref="CorrespondingStatesViscosityData.ReferenceModels"/>
    public TransportData? ReferenceModels { get; init; }

    /// <inheritdoc cref="CorrespondingStatesViscosityData.BlendsGasRule"/>
    public bool BlendsGasRule { get; init; }
}

/// <summary>The usual form: the sum of three separate contributions.</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
/// <param name="Dilute">Conductivity in the limit of zero density.</param>
/// <param name="Residual">Contribution of the density.</param>
/// <param name="Critical">Enhancement near the critical point.</param>
internal sealed record StagedConductivityData(
    string Reference,
    DiluteConductivityData Dilute,
    ResidualConductivityData Residual,
    CriticalConductivityData Critical) : ConductivityData(Reference);

// ---- Conductivity in the limit of zero density. ----

/// <summary>Conductivity in the limit of zero density.</summary>
internal abstract record DiluteConductivityData;

/// <summary>A contribution whose equations are in the program.</summary>
internal sealed record BuiltInDiluteConductivityData(string ModelName) : DiluteConductivityData;

/// <summary>A contribution written as a formula.</summary>
internal sealed record FormulaDiluteConductivityData(FormulaData Formula) : DiluteConductivityData;

/// <summary>(sum of A·Tr^n) / (sum of B·Tr^m) with Tr = T/ReducingTemperature.</summary>
internal sealed record PolynomialRatioDiluteConductivityData(
    ImmutableArray<PowerCoefficients> Numerator,
    ImmutableArray<PowerCoefficients> Denominator,
    double ReducingTemperature) : DiluteConductivityData;

/// <summary>
/// ViscosityFactor·(dilute viscosity in µPa·s) + sum of A·tau^t, with the tau of the equation of state.
/// </summary>
internal sealed record ViscosityAndPowersDiluteConductivityData(
    double ViscosityFactor, ImmutableArray<PowerCoefficients> Rows) : DiluteConductivityData;

// ---- Contribution of the density. ----

/// <summary>Contribution of the density to the conductivity.</summary>
internal abstract record ResidualConductivityData;

/// <summary>A contribution written as a formula.</summary>
internal sealed record FormulaResidualConductivityData(FormulaData Formula) : ResidualConductivityData;

/// <summary>Sum of B·(ReducingTemperature/T)^t·(rho/ReducingMassDensity)^d.</summary>
/// <param name="Rows">Coefficients of the sum.</param>
/// <param name="ReducingTemperature">In K.</param>
/// <param name="ReducingMassDensity">In kg/m³.</param>
internal sealed record PolynomialResidualConductivityData(
    ImmutableArray<DensityTemperatureCoefficients> Rows, double ReducingTemperature, double ReducingMassDensity)
    : ResidualConductivityData;

/// <summary>Sum of A·tau^t·delta^d·exp(-gamma·delta^l), with the tau and delta of the equation of state.</summary>
internal sealed record DampedPolynomialResidualConductivityData(ImmutableArray<DampedPolynomialCoefficients> Rows)
    : ResidualConductivityData;

// ---- Enhancement near the critical point. ----

/// <summary>Enhancement of the conductivity near the critical point.</summary>
internal abstract record CriticalConductivityData;

/// <summary>An enhancement whose equations are in the program; "None" stands for no enhancement.</summary>
internal sealed record BuiltInCriticalConductivityData(string ModelName) : CriticalConductivityData;

/// <summary>Parameters of the simplified crossover model of Olchowy and Sengers.</summary>
/// <param name="CutoffWaveNumber">q_D in 1/m.</param>
/// <param name="CorrelationLength">Amplitude zeta_0 of the correlation length in m.</param>
/// <param name="CompressibilityAmplitude">Amplitude GAMMA of the compressibility.</param>
/// <param name="CompressibilityExponent">Critical exponent gamma.</param>
/// <param name="Amplitude">Universal amplitude R0.</param>
/// <param name="ReferenceTemperature">
/// Temperature in K where the enhancement vanishes, or null for 1.5 times the reducing temperature.
/// </param>
internal sealed record OlchowySengersData(
    double CutoffWaveNumber,
    double CorrelationLength,
    double CompressibilityAmplitude,
    double CompressibilityExponent,
    double Amplitude,
    double? ReferenceTemperature) : CriticalConductivityData
{
    /// <summary>The values that apply when a file does not give a parameter.</summary>
    public static readonly OlchowySengersData Default = new(
        CutoffWaveNumber: 2e9,
        CorrelationLength: 1.94e-10,
        CompressibilityAmplitude: 0.0496,
        CompressibilityExponent: 1.239,
        Amplitude: 1.03,
        ReferenceTemperature: null);
}
