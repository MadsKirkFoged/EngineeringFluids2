using System.Collections.Immutable;

namespace CoolPropSharp.Data;

/// <summary>An equation of state in terms of the Helmholtz energy, with its constants and limits.</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
/// <param name="HeatCapacityReference">BibTeX key for the ideal-gas part; often empty.</param>
/// <param name="GasConstant">
/// The gas constant in J/(mol·K) the equation was fitted with. It differs slightly between fluids and must not be
/// replaced by today's value.
/// </param>
/// <param name="MolarMass">In kg/mol.</param>
/// <param name="AcentricFactor">Acentric factor.</param>
/// <param name="IsPseudoPure">True for a mixture, such as air, that is described like a pure fluid.</param>
/// <param name="MaximumTemperature">Upper validity limit in K.</param>
/// <param name="MaximumPressure">Upper validity limit in Pa.</param>
/// <param name="Reducing">
/// The point that reduces temperature and density: tau = Reducing.Temperature / T and
/// delta = rho / Reducing.MolarDensity.
/// </param>
/// <param name="ColdestSaturatedLiquid">Saturated liquid at the lowest temperature of the equation.</param>
/// <param name="ColdestSaturatedVapour">Saturated vapour at the lowest temperature of the equation.</param>
/// <param name="CaloricAnchor">
/// The state whose enthalpy and entropy are the zero of the caloric saturation curves, or null.
/// </param>
/// <param name="HighestSaturationPressure">The state of highest saturation pressure; pseudo-pure fluids only.</param>
/// <param name="HighestSaturationTemperature">
/// The state of highest saturation temperature; pseudo-pure fluids only.
/// </param>
/// <param name="ResidualTerms">Terms of the residual part.</param>
/// <param name="IdealGasTerms">Terms of the ideal-gas part.</param>
/// <param name="IdealGasPrefactor">Multiplies the whole ideal-gas part. 1 for all shipped fluids.</param>
/// <param name="Superancillary">Accurate saturation curves, or null for pseudo-pure fluids.</param>
/// <param name="CriticalSplines">Saturation densities next to the critical point, or null.</param>
internal sealed record EquationOfStateData(
    string Reference,
    string HeatCapacityReference,
    double GasConstant,
    double MolarMass,
    double AcentricFactor,
    bool IsPseudoPure,
    double MaximumTemperature,
    double MaximumPressure,
    StatePoint Reducing,
    StatePoint ColdestSaturatedLiquid,
    StatePoint ColdestSaturatedVapour,
    StatePoint? CaloricAnchor,
    StatePoint? HighestSaturationPressure,
    StatePoint? HighestSaturationTemperature,
    ImmutableArray<HelmholtzTermData> ResidualTerms,
    ImmutableArray<HelmholtzTermData> IdealGasTerms,
    double IdealGasPrefactor,
    SuperancillaryData? Superancillary,
    CriticalSplinesData? CriticalSplines)
{
    /// <summary>
    /// What the user added to the enthalpies and entropies of the data file to choose another reference state.
    /// </summary>
    public CaloricShift CaloricShift { get; init; }

    /// <summary>
    /// Triple-point temperature in K and lower limit of the equation. The files also have a field "Ttriple", which
    /// differs for 16 fluids; the original ignores it.
    /// </summary>
    public double TripleTemperature => ColdestSaturatedLiquid.Temperature;

    /// <summary>Triple-point pressure in Pa.</summary>
    public double TriplePressure => ColdestSaturatedLiquid.Pressure;
}

/// <summary>
/// Saturation curves that reproduce the equation of state nearly to machine precision: Bell and Alpert,
/// "fastchebpure".
/// </summary>
/// <param name="Pressure">Saturation pressure in Pa as a function of temperature in K.</param>
/// <param name="LiquidDensity">Saturated-liquid density in mol/m³ as a function of temperature.</param>
/// <param name="VapourDensity">Saturated-vapour density in mol/m³ as a function of temperature.</param>
/// <param name="CriticalTemperature">
/// The temperature in K where the equation itself is critical. It differs from the published critical point in many
/// fluids.
/// </param>
/// <param name="CriticalDensity">The density in mol/m³ that belongs to it.</param>
internal sealed record SuperancillaryData(
    ImmutableArray<ChebyshevInterval> Pressure,
    ImmutableArray<ChebyshevInterval> LiquidDensity,
    ImmutableArray<ChebyshevInterval> VapourDensity,
    double CriticalTemperature,
    double CriticalDensity);

/// <summary>A Chebyshev series that is valid between two values of its variable.</summary>
/// <param name="Minimum">Lower end of the interval.</param>
/// <param name="Maximum">Upper end of the interval.</param>
/// <param name="Coefficients">Coefficients, lowest order first.</param>
internal sealed record ChebyshevInterval(double Minimum, double Maximum, ImmutableArray<double> Coefficients);

/// <summary>
/// Saturation densities just below the critical temperature. They solve
/// T = c0·rho³ + c1·rho² + c2·rho + c3.
/// </summary>
/// <param name="MinimumTemperature">In K.</param>
/// <param name="MaximumTemperature">In K.</param>
/// <param name="MinimumDensity">Lower limit of the vapour density in mol/m³.</param>
/// <param name="MaximumDensity">Upper limit of the liquid density in mol/m³.</param>
/// <param name="Liquid">The four coefficients for the liquid, highest power first.</param>
/// <param name="Vapour">The four coefficients for the vapour, highest power first.</param>
internal sealed record CriticalSplinesData(
    double MinimumTemperature,
    double MaximumTemperature,
    double MinimumDensity,
    double MaximumDensity,
    ImmutableArray<double> Liquid,
    ImmutableArray<double> Vapour);
