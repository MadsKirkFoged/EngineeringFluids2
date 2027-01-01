using System.Collections.Frozen;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Cubics;

/// <summary>
/// Pressure and densities of a boiling pure fluid: I. H. Bell and U. K. Deiters, Ind. Eng. Chem. Res. 60 (2021) 9983.
/// </summary>
/// <remarks>
/// With the reduced temperature R·T·b/a(T), the saturation curve of a cubic equation is the same for all fluids. So it can be
/// tabulated once, almost to the last digit.
/// </remarks>
/// <param name="Pressure">p·b²/a(T).</param>
/// <param name="LiquidDensity">rho·b.</param>
/// <param name="VapourDensity">rho·b.</param>
internal sealed record SaturationTables(ChebyshevCurve Pressure, ChebyshevCurve LiquidDensity, ChebyshevCurve VapourDensity)
{
    private const string FileName = "saturation_of_cubics.json";

    private static readonly Lazy<FrozenDictionary<string, SaturationTables>> s_shipped = new(ReadAll);

    /// <summary>The slope of <see cref="Pressure"/>.</summary>
    public ChebyshevCurve PressureSlope { get; } = new(Pressure.Pieces.Select(piece => piece.Derivative()));

    /// <summary>The lowest value of the reduced temperature.</summary>
    public double Lowest => Pressure.Lower;

    /// <summary>The value at the critical point.</summary>
    public double Highest => Pressure.Upper;

    public static SaturationTables Of(CubicForm form) => s_shipped.Value[form.Name];

    private static FrozenDictionary<string, SaturationTables> ReadAll()
    {
        DataNode file = DataNode.ParseAll(DataArchive.ReadText($"cubics/{FileName}"), FileName).Single();
        CubicForm[] forms = [CubicForm.SoaveRedlichKwong, CubicForm.PengRobinson];
        return forms.ToFrozenDictionary(form => form.Name, form =>
        {
            DataNode tables = file.Child(form.Name);
            return new SaturationTables(
                ReadCurve(tables, "pressure"), ReadCurve(tables, "liquidDensity"), ReadCurve(tables, "vapourDensity"));
        });
    }

    private static ChebyshevCurve ReadCurve(DataNode tables, string name) => new(tables.Children(name).Select(
        piece => new ChebyshevSeries(
            piece.Number("from"), piece.Number("to"), piece.Numbers("coefficients").AsSpan())));
}
