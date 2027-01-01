using System.IO.Compression;
using System.Text.Json;
using CoolPropSharp.Numerics;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.Tests.Saturation;

/// <summary>
/// Reads the saturation data of the fluid files straight from the archive inside the library. The tests of this folder
/// can so cover every fluid without depending on the data reader of the library.
/// </summary>
internal static class FluidDataFiles
{
    private static readonly Dictionary<string, JsonElement> s_files = ReadAll();

    /// <summary>These tests need no enthalpy, so asking for it is a mistake.</summary>
    private static readonly CaloricEquations s_noCaloricEquations = new(Unavailable, Unavailable, Unavailable);

    public static IEnumerable<string> FluidNames => s_files.Keys.Order();

    public static IEnumerable<string> FluidsWithSuperancillary =>
        FluidNames.Where(name => EquationOfState(name).TryGetProperty("SUPERANCILLARY", out _));

    public static IEnumerable<string> FluidsWithMeltingLine =>
        FluidNames.Where(name => Ancillaries(name).TryGetProperty("melting_line", out _));

    public static JsonElement Ancillaries(string fluid) => s_files[fluid].GetProperty("ANCILLARIES");

    public static JsonElement Superancillary(string fluid) => EquationOfState(fluid).GetProperty("SUPERANCILLARY");

    public static SuperancillaryCurves SuperancillaryCurves(string fluid, CaloricEquations? equations = null)
    {
        JsonElement data = Superancillary(fluid);
        JsonElement meta = data.GetProperty("meta");
        return new SuperancillaryCurves(
            Curve(data.GetProperty("jexpansions_p")),
            Curve(data.GetProperty("jexpansions_rhoL")),
            Curve(data.GetProperty("jexpansions_rhoV")),
            Number(meta, "Tcrittrue / K"),
            Number(meta, "rhocrittrue / mol/m^3"),
            equations ?? s_noCaloricEquations);
    }

    public static AncillaryCurve Ancillary(string fluid, string key)
    {
        JsonElement data = Ancillaries(fluid).GetProperty(key);
        string type = data.GetProperty("type").GetString()!;
        if (type == "rational_polynomial")
        {
            return new RationalAncillary(
                Numbers(data, "A"),
                Numbers(data, "B"),
                Number(data, "max_abs_error"),
                Number(data, "Tmin"),
                Number(data, "Tmax"));
        }

        PowerLawForm form = type == "rhoLnoexp" ? PowerLawForm.Linear
            : data.GetProperty("using_tau_r").GetBoolean() ? PowerLawForm.ExponentialOverTemperature
            : PowerLawForm.Exponential;
        return new PowerLawAncillary(
            form,
            Number(data, "reducing_value"),
            Number(data, "T_r"),
            Numbers(data, "n"),
            Numbers(data, "t"),
            Number(data, "Tmin"),
            Number(data, "Tmax"));
    }

    public static MeltingLine MeltingLine(string fluid)
    {
        JsonElement data = Ancillaries(fluid).GetProperty("melting_line");
        string type = data.GetProperty("type").GetString()!;
        return new MeltingLine(data.GetProperty("parts").EnumerateArray().Select(part => MeltingLinePart(type, part)));
    }

    private static MeltingLinePart MeltingLinePart(string type, JsonElement part) => type switch
    {
        "Simon" => new SimonMeltingPart(
            Number(part, "T_0"),
            Number(part, "p_0"),
            Number(part, "a"),
            Number(part, "c"),
            Number(part, "T_min"),
            Number(part, "T_max")),
        "polynomial_in_Tr" => PolynomialPart(MeltingVariable.ReducedTemperature, part),
        "polynomial_in_Theta" => PolynomialPart(MeltingVariable.DistanceFromReference, part),
        _ => throw new InvalidDataException($"Unknown melting line type '{type}'."),
    };

    private static PolynomialMeltingPart PolynomialPart(MeltingVariable variable, JsonElement part) => new(
        variable,
        Number(part, "T_0"),
        Number(part, "p_0"),
        Numbers(part, "a"),
        Numbers(part, "t"),
        Number(part, "T_min"),
        Number(part, "T_max"));

    private static ChebyshevCurve Curve(JsonElement pieces) => new(pieces.EnumerateArray().Select(piece =>
        new ChebyshevSeries(Number(piece, "xmin"), Number(piece, "xmax"), Numbers(piece, "coef"))));

    private static JsonElement EquationOfState(string fluid) => s_files[fluid].GetProperty("EOS")[0];

    private static double Number(JsonElement parent, string key) => parent.GetProperty(key).GetDouble();

    private static double[] Numbers(JsonElement parent, string key) =>
        parent.GetProperty(key).EnumerateArray().Select(element => element.GetDouble()).ToArray();

    private static double Unavailable(double temperature, double density) =>
        throw new InvalidOperationException("This test has no equation of state.");

    private static Dictionary<string, JsonElement> ReadAll()
    {
        using Stream resource = typeof(FluidModel).Assembly.GetManifestResourceStream("CoolPropSharp.data.zip")!;
        using var archive = new ZipArchive(resource);
        var files = new Dictionary<string, JsonElement>();
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string[] path = entry.FullName.Split('/', '\\');
            if (path is ["fluids" or "added-fluids", var fileName] && fileName.EndsWith(".json"))
            {
                using Stream stream = entry.Open();
                files[Path.GetFileNameWithoutExtension(fileName)] = JsonDocument.Parse(stream).RootElement;
            }
        }

        return files;
    }
}
