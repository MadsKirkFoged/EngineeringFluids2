namespace CoolPropSharp.Data.Reading;

/// <summary>
/// The file with melting and sublimation lines that the fluid files of CoolProp do not contain:
/// <c>data/solids/melting-and-sublimation.json</c>.
/// </summary>
/// <remarks>
/// They are kept apart from the fluid files for a reason. The melting line of a fluid file is a limit for all states of the fluid.
/// These lines are not: they only answer questions about the solid, so no state is refused because of them.
/// </remarks>
internal static class SolidLinesFile
{
    private const string FileName = "melting-and-sublimation.json";

    private static readonly Lazy<DataNode> s_fluids = new(
        () => DataNode.ParseAll(DataArchive.ReadText($"solids/{FileName}"), FileName).Single().Child("fluids"));

    /// <summary>Returns the lines of a fluid, or null when the file has none.</summary>
    /// <param name="fluidName">Canonical name.</param>
    public static SolidLinesData? Find(string fluidName) =>
        s_fluids.Value.OptionalChild(fluidName) is { } fluid
            ? new SolidLinesData(
                SaturationReader.ReadMeltingLine(fluid.OptionalChild("melting_line")),
                ReadSublimationLine(fluid.OptionalChild("sublimation_line")))
            : null;

    private static SublimationLineData? ReadSublimationLine(DataNode? block)
    {
        if (block is not { } line)
        {
            return null;
        }

        SublimationForm form = ReadForm(line);
        return new SublimationLineData(
            line.Text("BibTeX"), [.. line.Children("parts").Select(part => ReadSegment(part, form))]);
    }

    private static SublimationForm ReadForm(DataNode line) => line.Text("type") switch
    {
        "powers_of_inverse_T" => SublimationForm.InverseTemperature,
        "powers_of_Tr" => SublimationForm.ReducedTemperature,
        "powers_of_distance" => SublimationForm.DistanceFromReference,
        "differences_of_powers" => SublimationForm.DifferenceFromReference,
        string other => throw line.Error($"\"{other}\" is not a known type of sublimation line"),
    };

    private static SublimationSegmentData ReadSegment(DataNode part, SublimationForm form) => new(
        form,
        part.OptionalNumber("T_0") ?? 1,
        part.Number("p_0"),
        part.Powers("a", "t"),
        part.Number("T_min"),
        part.Number("T_max"));
}
