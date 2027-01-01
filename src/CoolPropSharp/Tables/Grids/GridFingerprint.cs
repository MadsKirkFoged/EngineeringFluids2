using System.Security.Cryptography;
using System.Text;

namespace CoolPropSharp.Tables.Grids;

/// <summary>
/// A checksum of everything that the numbers of a grid depend on. Stored numbers with another fingerprint are useless.
/// </summary>
/// <remarks>
/// It contains the points of the grid, the <see cref="SourceSettings"/> and the properties of the fluid at a few states. These
/// change with the data of the fluid and the reference state. That is safer than a list of all the data that a model uses, which would
/// have to be kept up to date. The surfaces have a <see cref="Surfaces.SurfaceFingerprint"/> for the same purpose.
/// </remarks>
internal static class GridFingerprint
{
    private static readonly double[] s_reducedTemperatures = [0.7, 0.95, 1.3];
    private static readonly double[] s_reducedPressures = [0.05, 0.9, 4];

    public static byte[] Of(UniformTable table, FluidModel source)
    {
        var states =
            from temperature in s_reducedTemperatures
            from pressure in s_reducedPressures
            select Describe(
                source, temperature * table.Limits.CriticalTemperature, pressure * table.Limits.CriticalPressure);

        var text = new StringBuilder();
        text.AppendLine($"{source.GetType().Name} {source.Name} {table.Variable}");
        text.AppendLine(SourceSettings.Of(source));
        text.AppendLine(Describe(table.Columns)).AppendLine(Describe(table.Rows));
        text.AppendLine(Describe(table.Limits)).AppendJoin('\n', states);
        return SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()));
    }

    private static string Describe(GridAxis axis) =>
        InvariantText.Of($"{axis.Count} from {axis.Minimum:R} to {axis.Maximum:R}");

    /// <summary>The text of the record itself would depend on the language of the user.</summary>
    private static string Describe(TableLimits limits) => InvariantText.Of(
        $"{limits.LowestTemperature:R} {limits.HighestTemperature:R} {limits.LowestPressure:R} {limits.HighestPressure:R} "
        + $"{limits.CriticalTemperature:R} {limits.CriticalPressure:R} {limits.CriticalDensity:R} {limits.CriticalEntropy:R}");

    private static string Describe(FluidModel source, double temperature, double pressure)
    {
        try
        {
            FluidState state = source.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
            Property[] properties =
                [.. UniformTable.StoredProperties(Property.Temperature), .. UniformTable.TransportProperties];
            return string.Join(' ', properties.Select(
                property => InvariantText.Of($"{UniformTableBuilder.ValueOrNaN(state, property):R}")));
        }
        catch (FluidPropertyException problem)
        {
            return problem.GetType().Name;
        }
    }
}
