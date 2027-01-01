using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Water97;

/// <summary>Explicit equations for the volume in region 3, one for each of its 26 subregions a to z.</summary>
/// <remarks>
/// IAPWS SR5-05(2016). The equations are the start values for the density search in
/// <see cref="NearCriticalEquation"/>.
/// </remarks>
internal static class NearCriticalVolume
{
    private static readonly Dictionary<string, SubregionEquation> s_equations =
        WaterCoefficients.ReadNamed("region-3-volume", "subregions", node => new SubregionEquation(node));

    /// <summary>Returns the volume in m³/kg.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="side">The side of the saturation line, needed only for a saturated state.</param>
    public static double At(double temperature, double pressure, Side? side = null) =>
        InSubregion(NearCriticalSubregions.At(temperature, pressure, side), temperature, pressure);

    /// <summary>Returns the volume in m³/kg from the equation of one subregion.</summary>
    public static double InSubregion(char subregion, double temperature, double pressure) =>
        s_equations[subregion.ToString()].At(temperature, pressure / 1e6);

    /// <summary>
    /// v/v* = [sum of n·((p/p* - a)^c)^I·((T/T* - b)^d)^J]^e, but the exponential function of the sum in subregion n.
    /// </summary>
    private sealed class SubregionEquation(DataNode node)
    {
        private readonly bool _isExponential = node.Text("name") == "n";
        private readonly double _volume = node.Number("v*");
        private readonly double _pressure = node.Number("p*");
        private readonly double _temperature = node.Number("T*");
        private readonly double _a = node.Number("a");
        private readonly double _b = node.Number("b");
        private readonly double _c = node.Number("c");
        private readonly double _d = node.Number("d");
        private readonly double _e = node.Number("e");
        private readonly PowerSum _sum = PowerSum.Read(node, "terms");

        /// <param name="temperature">In K.</param>
        /// <param name="pressure">In MPa.</param>
        public double At(double temperature, double pressure)
        {
            double x = Power(pressure / _pressure - _a, _c);
            double y = Power(temperature / _temperature - _b, _d);
            double sum = _sum.At(x, y);
            return _volume * (_isExponential ? Math.Exp(sum) : Power(sum, _e));
        }

        /// <summary>Most exponents are 1. The others are 1/4, 1/2 and 4.</summary>
        private static double Power(double x, double exponent) => exponent == 1 ? x : Math.Pow(x, exponent);
    }
}
