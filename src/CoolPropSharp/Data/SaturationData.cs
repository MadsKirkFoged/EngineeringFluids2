using System.Collections.Immutable;

namespace CoolPropSharp.Data;

/// <summary>
/// Approximate saturation curves, called ancillaries. For a pure fluid the bubble and the dew pressure are the same.
/// </summary>
/// <param name="BubblePressure">Pressure in Pa of the saturated liquid.</param>
/// <param name="DewPressure">Pressure in Pa of the saturated vapour.</param>
/// <param name="LiquidDensity">In mol/m³.</param>
/// <param name="VapourDensity">In mol/m³.</param>
/// <param name="LiquidEnthalpy">
/// Enthalpy in J/mol of the saturated liquid, minus that of <see cref="EquationOfStateData.CaloricAnchor"/>.
/// </param>
/// <param name="EnthalpyOfVaporisation">Vapour minus liquid enthalpy in J/mol.</param>
/// <param name="LiquidEntropy">
/// Entropy in J/(mol·K) of the saturated liquid, minus that of <see cref="EquationOfStateData.CaloricAnchor"/>.
/// </param>
/// <param name="EntropyOfVaporisation">Vapour minus liquid entropy in J/(mol·K).</param>
internal sealed record SaturationCurvesData(
    SaturationCurveData BubblePressure,
    SaturationCurveData DewPressure,
    SaturationCurveData LiquidDensity,
    SaturationCurveData VapourDensity,
    RationalPolynomialData? LiquidEnthalpy,
    RationalPolynomialData? EnthalpyOfVaporisation,
    RationalPolynomialData? LiquidEntropy,
    RationalPolynomialData? EntropyOfVaporisation);

/// <summary>
/// A saturation curve in powers of theta = 1 - T/ReducingTemperature. With S = sum of n·theta^t the value is
/// ReducingValue·(1 + S), or ReducingValue·exp(S), or ReducingValue·exp(S·ReducingTemperature/T).
/// </summary>
/// <param name="Rows">The factors n and exponents t.</param>
/// <param name="ReducingTemperature">In K.</param>
/// <param name="ReducingValue">Value of the curve at the reducing temperature.</param>
/// <param name="IsExponential">True for the forms with the exponential function.</param>
/// <param name="DividesByReducedTemperature">
/// True for the form with the factor ReducingTemperature/T. The description text in a few files says otherwise; the
/// flag is right.
/// </param>
/// <param name="MinimumTemperature">In K.</param>
/// <param name="MaximumTemperature">In K.</param>
internal sealed record SaturationCurveData(
    ImmutableArray<PowerCoefficients> Rows,
    double ReducingTemperature,
    double ReducingValue,
    bool IsExponential,
    bool DividesByReducedTemperature,
    double MinimumTemperature,
    double MaximumTemperature);

/// <summary>A quotient of two polynomials in the temperature in K.</summary>
/// <param name="Numerator">Coefficients, lowest power first.</param>
/// <param name="Denominator">Coefficients, lowest power first.</param>
/// <param name="MaximumAbsoluteError">Largest deviation from the equation of state, in the unit of the curve.</param>
/// <param name="MinimumTemperature">In K.</param>
/// <param name="MaximumTemperature">In K.</param>
internal sealed record RationalPolynomialData(
    ImmutableArray<double> Numerator,
    ImmutableArray<double> Denominator,
    double MaximumAbsoluteError,
    double MinimumTemperature,
    double MaximumTemperature);

/// <summary>Surface tension in N/m: sum of a·(1 - T/CriticalTemperature)^n.</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
/// <param name="Rows">The factors a and exponents n.</param>
/// <param name="CriticalTemperature">In K. In some fluids it differs from that of the equation of state.</param>
internal sealed record SurfaceTensionData(
    string Reference, ImmutableArray<PowerCoefficients> Rows, double CriticalTemperature);

/// <summary>Melting pressure as a function of temperature, in one or more segments.</summary>
/// <param name="Reference">BibTeX key of the publication.</param>
/// <param name="Segments">The segments in the order of the file, for water one for each kind of ice.</param>
internal sealed record MeltingLineData(string Reference, ImmutableArray<MeltingSegmentData> Segments);

/// <summary>A part of a melting line. T0 and p0 are its reference point.</summary>
/// <param name="ReferenceTemperature">T0 in K.</param>
/// <param name="ReferencePressure">p0 in Pa.</param>
/// <param name="StartTemperature">
/// In K. For ice Ih it is higher than <paramref name="EndTemperature"/>, because the pressure rises as the
/// temperature falls.
/// </param>
/// <param name="EndTemperature">In K.</param>
internal abstract record MeltingSegmentData(
    double ReferenceTemperature, double ReferencePressure, double StartTemperature, double EndTemperature);

/// <summary>The Simon equation p = p0 + a·((T/T0)^c - 1).</summary>
internal sealed record SimonMeltingSegmentData(
    double ReferenceTemperature,
    double ReferencePressure,
    double StartTemperature,
    double EndTemperature,
    double A,
    double C)
    : MeltingSegmentData(ReferenceTemperature, ReferencePressure, StartTemperature, EndTemperature);

/// <summary>p = p0 + a·ln(T/T0).</summary>
internal sealed record LogarithmicMeltingSegmentData(
    double ReferenceTemperature,
    double ReferencePressure,
    double StartTemperature,
    double EndTemperature,
    double A)
    : MeltingSegmentData(ReferenceTemperature, ReferencePressure, StartTemperature, EndTemperature);

/// <summary>p = p0·(1 + sum of a·((T/T0)^t - 1)).</summary>
internal sealed record ReducedTemperatureMeltingSegmentData(
    double ReferenceTemperature,
    double ReferencePressure,
    double StartTemperature,
    double EndTemperature,
    ImmutableArray<PowerCoefficients> Rows)
    : MeltingSegmentData(ReferenceTemperature, ReferencePressure, StartTemperature, EndTemperature);

/// <summary>p = p0·(1 + sum of a·(T/T0 - 1)^t).</summary>
internal sealed record ReducedDistanceMeltingSegmentData(
    double ReferenceTemperature,
    double ReferencePressure,
    double StartTemperature,
    double EndTemperature,
    ImmutableArray<PowerCoefficients> Rows)
    : MeltingSegmentData(ReferenceTemperature, ReferencePressure, StartTemperature, EndTemperature);
