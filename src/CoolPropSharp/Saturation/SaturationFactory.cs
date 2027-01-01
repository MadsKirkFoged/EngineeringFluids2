using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Saturation;

/// <summary>Turns the coefficients read from a data file into curves that can be evaluated.</summary>
internal static class SaturationFactory
{
    /// <summary>Creates an approximate curve for a saturation pressure or density.</summary>
    public static AncillaryCurve CreateAncillary(SaturationCurveData data) => new PowerLawAncillary(
        (data.IsExponential, data.DividesByReducedTemperature) switch
        {
            (false, _) => PowerLawForm.Linear,
            (true, false) => PowerLawForm.Exponential,
            (true, true) => PowerLawForm.ExponentialOverTemperature,
        },
        data.ReducingValue,
        data.ReducingTemperature,
        [.. data.Rows.Select(row => row.Factor)],
        [.. data.Rows.Select(row => row.Exponent)],
        data.MinimumTemperature,
        data.MaximumTemperature);

    /// <summary>Creates the melting line.</summary>
    public static MeltingLine CreateMeltingLine(MeltingLineData data) => new(data.Segments.Select(CreateMeltingPart));

    /// <summary>Creates the sublimation line.</summary>
    public static SublimationLine CreateSublimationLine(SublimationLineData data) =>
        new(data.Segments.Select(segment => new SublimationLinePart(segment)));

    /// <summary>Creates the accurate saturation curves of a pure fluid.</summary>
    /// <param name="data">The Chebyshev series for pressure and densities.</param>
    /// <param name="equation">The equation of state, for the other properties along the curves.</param>
    public static SuperancillaryCurves CreateSuperancillary(SuperancillaryData data, EquationOfState equation) => new(
        CreateCurve(data.Pressure),
        CreateCurve(data.LiquidDensity),
        CreateCurve(data.VapourDensity),
        data.CriticalTemperature,
        data.CriticalDensity,
        new CaloricEquations(
            (temperature, density) => equation.At(temperature, density).Enthalpy,
            (temperature, density) => equation.At(temperature, density).Entropy,
            (temperature, density) => equation.At(temperature, density).InternalEnergy));

    private static ChebyshevCurve CreateCurve(IEnumerable<ChebyshevInterval> pieces) =>
        new(pieces.Select(piece => new ChebyshevSeries(piece.Minimum, piece.Maximum, [.. piece.Coefficients])));

    private static MeltingLinePart CreateMeltingPart(MeltingSegmentData data) => data switch
    {
        SimonMeltingSegmentData simon => new SimonMeltingPart(
            simon.ReferenceTemperature,
            simon.ReferencePressure,
            simon.A,
            simon.C,
            simon.StartTemperature,
            simon.EndTemperature),
        LogarithmicMeltingSegmentData logarithmic => new LogarithmicMeltingPart(
            logarithmic.ReferenceTemperature,
            logarithmic.ReferencePressure,
            logarithmic.A,
            logarithmic.StartTemperature,
            logarithmic.EndTemperature),
        ReducedTemperatureMeltingSegmentData polynomial =>
            CreatePolynomialPart(MeltingVariable.ReducedTemperature, polynomial, polynomial.Rows),
        ReducedDistanceMeltingSegmentData polynomial =>
            CreatePolynomialPart(MeltingVariable.DistanceFromReference, polynomial, polynomial.Rows),
        _ => throw new ArgumentException($"There is no melting equation for {data.GetType().Name}.", nameof(data)),
    };

    private static PolynomialMeltingPart CreatePolynomialPart(
        MeltingVariable variable, MeltingSegmentData data, IReadOnlyCollection<PowerCoefficients> rows) => new(
            variable,
            data.ReferenceTemperature,
            data.ReferencePressure,
            [.. rows.Select(row => row.Factor)],
            [.. rows.Select(row => row.Exponent)],
            data.StartTemperature,
            data.EndTemperature);
}
