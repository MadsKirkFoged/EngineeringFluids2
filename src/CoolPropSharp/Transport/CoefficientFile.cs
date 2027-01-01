using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Transport;

/// <summary>
/// Reads the files in <c>data/transport</c>: tables of correlations whose equations are in the program. Each file names
/// the publication its numbers come from.
/// </summary>
internal static class CoefficientFile
{
    /// <param name="name">Name of the file without folder and extension.</param>
    public static DataNode Read(string name) =>
        DataNode.ParseAll(DataArchive.ReadText($"transport/{name}.json"), $"{name}.json").Single();

    /// <summary>Reads columns g, r and s of a sum of g·delta^r·tau^s.</summary>
    /// <param name="node">The object with the three lists.</param>
    /// <param name="factors">Name of the list of factors.</param>
    public static ImmutableArray<DensityTemperatureCoefficients> ReadDensityTemperatureSum(
        this DataNode node, string factors = "g") => node.Rows(
            row => new DensityTemperatureCoefficients(row[factors], row["r"], row["s"]), factors, "r", "s");
}
