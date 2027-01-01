using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Water97;

/// <summary>Finds the subregion of region 3 that a temperature and a pressure belong to.</summary>
/// <remarks>
/// IAPWS SR5-05(2016), tables 2 and 10. For a given pressure, lines divide the temperatures into intervals. The lines
/// are named after the subregions they separate: line cd lies between c and d.
/// </remarks>
internal static class NearCriticalSubregions
{
    // Pressures in MPa at which a boundary line meets the saturation line.
    private const double SaturationMeetsCd = 19.00881189173929;
    private const double SaturatedVapourChanges = 20.5;
    private const double SaturationMeetsQu = 21.04336732;
    private const double SaturatedVapourMeetsWx = 21.90096265;
    private const double SaturatedLiquidMeetsUv = 21.93161551;
    private const double Critical = 22.064;

    private static readonly Dictionary<string, DividingLine> s_lines =
        WaterCoefficients.ReadNamed("region-3-dividing-lines", "lines", node => new DividingLine(node));

    /// <summary>Returns the letter of the subregion.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="side">
    /// The side of the saturation line, needed only for a state on this line or next to it. A small error of the
    /// temperature may then lead to a subregion on the other side, whose equation gives the volume of the other phase.
    /// </param>
    public static char At(double temperature, double pressure, Side? side = null)
    {
        char subregion = Find(temperature, pressure / 1e6);
        return side switch
        {
            Side.Liquid => OnLiquidSide(subregion, pressure / 1e6),
            Side.Vapour => OnVapourSide(subregion, pressure / 1e6),
            _ => subregion,
        };
    }

    // The next two functions cross the saturation line: from a subregion that touches it to its neighbour on the other
    // side. The pressure alone does not decide. Next to 21.9316 MPa, u and y touch the line within a few millikelvin of
    // each other, and coming from x only u leads to the density of the liquid.

    private static char OnLiquidSide(char subregion, double p) => subregion switch
    {
        't' => p <= SaturationMeetsCd ? 'c' : 's',
        'r' or 'k' => 's',
        'x' => 'u',
        'z' => p <= SaturatedLiquidMeetsUv ? 'u' : 'y',
        _ => subregion,
    };

    private static char OnVapourSide(char subregion, double p) => subregion switch
    {
        'c' => 't',
        's' => p < SaturatedVapourChanges ? 't' : 'r',
        'u' => p < SaturatedVapourMeetsWx ? 'x' : 'z',
        'y' => 'z',
        _ => subregion,
    };

    /// <summary>Returns the temperature in K of a dividing line.</summary>
    /// <param name="name">The two subregions it separates, for example "cd".</param>
    /// <param name="pressure">In MPa.</param>
    public static double LineAt(string name, double pressure) => name == "ef"
        ? 3.727888004 * (pressure - Critical) + WaterConstants.CriticalTemperature
        : s_lines[name].At(pressure);

    /// <param name="t">Temperature in K.</param>
    /// <param name="p">Pressure in MPa.</param>
    private static char Find(double t, double p)
    {
        bool UpTo(string line) => t <= LineAt(line, p);
        bool IsLiquid() => t <= SaturationLine.TemperatureAt(p * 1e6);

        return p switch
        {
            > 40 => UpTo("ab") ? 'a' : 'b',
            > 25 => UpTo("cd") ? 'c' : UpTo("ab") ? 'd' : UpTo("ef") ? 'e' : 'f',
            > 23.5 => UpTo("cd") ? 'c' : UpTo("gh") ? 'g' : UpTo("ef") ? 'h'
                : UpTo("ij") ? 'i' : UpTo("jk") ? 'j' : 'k',
            > 23 => UpTo("cd") ? 'c' : UpTo("gh") ? 'l' : UpTo("ef") ? 'h'
                : UpTo("ij") ? 'i' : UpTo("jk") ? 'j' : 'k',
            > 22.5 => UpTo("cd") ? 'c' : UpTo("gh") ? 'l' : UpTo("mn") ? 'm' : UpTo("ef") ? 'n'
                : UpTo("op") ? 'o' : UpTo("ij") ? 'p' : UpTo("jk") ? 'j' : 'k',
            > SaturationMeetsQu => UpTo("cd") ? 'c' : UpTo("qu") ? 'q' : UpTo("rx") ? FindNextToCriticalPoint(t, p)
                : UpTo("jk") ? 'r' : 'k',
            > SaturatedVapourChanges => UpTo("cd") ? 'c' : IsLiquid() ? 's' : UpTo("jk") ? 'r' : 'k',
            > SaturationMeetsCd => UpTo("cd") ? 'c' : IsLiquid() ? 's' : 't',
            _ => IsLiquid() ? 'c' : 't',
        };
    }

    /// <summary>The subregions u to z, in which the volume has the largest errors.</summary>
    private static char FindNextToCriticalPoint(double t, double p)
    {
        bool UpTo(string line) => t <= LineAt(line, p);

        return p switch
        {
            > 22.11 => UpTo("uv") ? 'u' : UpTo("ef") ? 'v' : UpTo("wx") ? 'w' : 'x',
            > Critical => UpTo("uv") ? 'u' : UpTo("ef") ? 'y' : UpTo("wx") ? 'z' : 'x',
            _ when t <= SaturationLine.TemperatureAt(p * 1e6) =>
                p > SaturatedLiquidMeetsUv && !UpTo("uv") ? 'y' : 'u',
            _ => p > SaturatedVapourMeetsWx && UpTo("wx") ? 'z' : 'x',
        };
    }

    /// <summary>A temperature as a sum of powers of the pressure in MPa, or of its logarithm.</summary>
    private sealed class DividingLine(DataNode node)
    {
        private readonly bool _isLogarithmic = node.Flag("logarithmic");
        private readonly PowerSum _sum = PowerSum.ReadInOneVariable(node, "terms");

        public double At(double pressure) => _sum.At(1, _isLogarithmic ? Math.Log(pressure) : pressure);
    }
}
