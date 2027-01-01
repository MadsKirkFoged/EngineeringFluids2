using CoolPropSharp.Saturation;

namespace CoolPropSharp.Tables;

/// <summary>
/// What the sample states in the fingerprint of tables do not show of the model that the tables are calculated from: its settings
/// and its melting line.
/// </summary>
/// <remarks>
/// Both decide which states are refused because the fluid would be frozen. These are holes in the tables, and a model that refuses
/// them must not use tables that contain them. The sample states are too few to come across the difference.
/// </remarks>
internal static class SourceSettings
{
    /// <summary>
    /// Returns settings and melting line as text. It is empty for cubic equations and IF97: they have no melting line, and of their
    /// settings only the gas constant matters for a single fluid, which changes every sample.
    /// </summary>
    public static string Of(FluidModel source) => source is PureFluidModel fluid
        ? $"{fluid.Options} {string.Join(' ', MeltingTemperatures(fluid.Equations.MeltingLine))}"
        : "";

    /// <summary>
    /// The melting temperatures in K at some pressures. Most of these are low, because the first parts of a line with several parts
    /// are short.
    /// </summary>
    private static IEnumerable<string> MeltingTemperatures(MeltingLine? line)
    {
        const int Count = 21;
        if (line is null)
        {
            yield break;
        }

        for (int i = 0; i < Count; i++)
        {
            double fraction = Math.Pow((double)i / (Count - 1), 4);
            double pressure = double.Lerp(line.Start.Pressure, line.End.Pressure, fraction);
            yield return InvariantText.Of($"{MeltingTemperatureOrNaN(line, pressure):R}");
        }
    }

    private static double MeltingTemperatureOrNaN(MeltingLine line, double pressure)
    {
        try
        {
            return line.TemperatureAt(pressure);
        }
        catch (FluidPropertyException)
        {
            return double.NaN;
        }
    }
}
