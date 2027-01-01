using System.Collections.Immutable;

namespace CoolPropSharp.Data.Reading;

/// <summary>Reads the block "ANCILLARIES": saturation curves, surface tension and melting line.</summary>
internal static class SaturationReader
{
    public static SaturationCurvesData ReadSaturationCurves(DataNode ancillaries)
    {
        // A pure fluid has one curve for both pressures.
        bool isPure = ancillaries.Has("pS");
        SaturationCurveData bubblePressure = ReadCurve(ancillaries.Child(isPure ? "pS" : "pL"));
        return new SaturationCurvesData(
            BubblePressure: bubblePressure,
            DewPressure: isPure ? bubblePressure : ReadCurve(ancillaries.Child("pV")),
            LiquidDensity: ReadCurve(ancillaries.Child("rhoL")),
            VapourDensity: ReadCurve(ancillaries.Child("rhoV")),
            LiquidEnthalpy: ReadRationalPolynomial(ancillaries.OptionalChild("hL")),
            EnthalpyOfVaporisation: ReadRationalPolynomial(ancillaries.OptionalChild("hLV")),
            LiquidEntropy: ReadRationalPolynomial(ancillaries.OptionalChild("sL")),
            EntropyOfVaporisation: ReadRationalPolynomial(ancillaries.OptionalChild("sLV")));
    }

    public static SurfaceTensionData? ReadSurfaceTension(DataNode? block) =>
        block is { } tension
            ? new SurfaceTensionData(tension.Text("BibTeX"), tension.Powers("a", "n"), tension.Number("Tc"))
            : null;

    public static MeltingLineData? ReadMeltingLine(DataNode? block)
    {
        if (block is not { } line)
        {
            return null;
        }

        string type = line.Text("type");
        ImmutableArray<MeltingSegmentData> segments =
            [.. line.Children("parts").Select(part => ReadSegment(part, part.OptionalText("type") ?? type))];
        return segments.IsEmpty
            ? throw line.Error("\"parts\" is an empty list")
            : new MeltingLineData(line.Text("BibTeX"), segments);
    }

    private static SaturationCurveData ReadCurve(DataNode curve)
    {
        double lowest = curve.Number("Tmin");
        double highest = curve.Number("Tmax");
        if (lowest >= highest)
        {
            throw curve.Error("\"Tmin\" must be less than \"Tmax\"");
        }

        return new SaturationCurveData(
            curve.Powers("n", "t"),
            curve.PositiveNumber("T_r"),
            curve.PositiveNumber("reducing_value"),
            IsExponential: curve.Text("type") != "rhoLnoexp",
            DividesByReducedTemperature: curve.Flag("using_tau_r"),
            lowest,
            highest);
    }

    private static RationalPolynomialData? ReadRationalPolynomial(DataNode? block)
    {
        if (block is not { } curve)
        {
            return null;
        }

        return curve.Text("type") == "rational_polynomial"
            ? new RationalPolynomialData(
                curve.Numbers("A"),
                curve.Numbers("B"),
                curve.Number("max_abs_error"),
                curve.Number("Tmin"),
                curve.Number("Tmax"))
            : throw curve.Error("\"type\" must be \"rational_polynomial\"");
    }

    private static MeltingSegmentData ReadSegment(DataNode part, string type)
    {
        double referenceTemperature = part.Number("T_0");
        double referencePressure = part.Number("p_0");
        double start = part.Number("T_min");
        double end = part.Number("T_max");

        return type switch
        {
            "Simon" => new SimonMeltingSegmentData(
                referenceTemperature, referencePressure, start, end, part.Number("a"), part.Number("c")),
            "logarithmic" => new LogarithmicMeltingSegmentData(
                referenceTemperature, referencePressure, start, end, part.Number("a")),
            "polynomial_in_Tr" => new ReducedTemperatureMeltingSegmentData(
                referenceTemperature, referencePressure, start, end, part.Powers("a", "t")),
            "polynomial_in_Theta" => new ReducedDistanceMeltingSegmentData(
                referenceTemperature, referencePressure, start, end, part.Powers("a", "t")),
            _ => throw part.Error($"\"{type}\" is not a known type of melting line"),
        };
    }
}
