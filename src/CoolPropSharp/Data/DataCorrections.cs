using System.Collections.Immutable;

namespace CoolPropSharp.Data;

/// <summary>
/// Corrects proven mistakes in the data files of CoolProp when the files are read.
/// </summary>
/// <remarks>
/// Other mistakes were corrected in the files themselves. data/NOTICE.md names these files, and docs/DIFFERENCES.md has all proofs.
/// </remarks>
internal static class DataCorrections
{
    /// <summary>
    /// An ozone depletion potential is given relative to that of R11, which is 1. Eleven files contain this number,
    /// the marker for "unknown" with the wrong sign.
    /// </summary>
    private const double UnknownPotentialWithWrongSign = 99_999_999;

    // The triple point of ice V, ice VI and liquid water lies at 273.31 K and 632.4 MPa: IAPWS R14-08(2011) and
    // Wagner, Riethmann, Feistel and Harvey, J. Phys. Chem. Ref. Data 40 (2011) 043103. Two digits are swapped in
    // the file, which makes the melting pressure of ice VI 1.4 % too low.
    private const string WaterCasNumber = "7732-18-5";
    private const double WrongIceViPressure = 623.4e6;
    private const double RightIceViPressure = 632.4e6;

    public static FluidData Apply(FluidData fluid) => fluid with
    {
        Environment = CorrectOzoneDepletion(fluid.Environment),
        MeltingLine = fluid.Identity.CasNumber == WaterCasNumber
            ? CorrectIceVi(fluid.MeltingLine)
            : fluid.MeltingLine,
    };

    private static EnvironmentalData? CorrectOzoneDepletion(EnvironmentalData? environment) =>
        environment is { OzoneDepletionPotential: UnknownPotentialWithWrongSign }
            ? environment with { OzoneDepletionPotential = null }
            : environment;

    private static MeltingLineData? CorrectIceVi(MeltingLineData? line)
    {
        if (line is null)
        {
            return null;
        }

        ImmutableArray<MeltingSegmentData> segments =
        [
            .. line.Segments.Select(segment => segment.ReferencePressure == WrongIceViPressure
                ? segment with { ReferencePressure = RightIceViPressure }
                : segment),
        ];
        return line with { Segments = segments };
    }
}
