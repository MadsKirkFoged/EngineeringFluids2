using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids;

/// <summary>
/// A simple equation of state that needs only the critical point and the acentric factor. It gives starting values for
/// the density of a gas.
/// </summary>
/// <remarks>
/// G. Soave, Chem. Eng. Sci. 27 (1972) 1197. The two constants differ in the last digits from those that follow from
/// the conditions at the critical point. They are kept because a starting value decides which solution is found.
/// </remarks>
internal sealed class SoaveRedlichKwong
{
    private readonly double _gasConstant;
    private readonly double _temperature;
    private readonly double _attraction;
    private readonly double _volume;
    private readonly double _slope;

    /// <param name="gasConstant">In J/(mol·K).</param>
    /// <param name="temperature">Critical or reducing temperature in K.</param>
    /// <param name="pressure">The pressure in Pa that belongs to it.</param>
    /// <param name="acentricFactor">Acentric factor.</param>
    public SoaveRedlichKwong(double gasConstant, double temperature, double pressure, double acentricFactor)
    {
        double energy = gasConstant * temperature;
        _gasConstant = gasConstant;
        _temperature = temperature;
        _attraction = 0.42748023335403414 * energy * energy / pressure;
        _volume = 0.08664034999649577 * energy / pressure;
        _slope = 0.480 + 1.574 * acentricFactor - 0.176 * acentricFactor * acentricFactor;
    }

    /// <summary>Returns the lowest density in mol/m³ for a temperature in K and a pressure in Pa.</summary>
    public double DensityOfGas(double temperature, double pressure)
    {
        double energy = _gasConstant * temperature;
        double root = 1 + _slope * (1 - Math.Sqrt(temperature / _temperature));
        double a = _attraction * root * root * pressure / (energy * energy);
        double b = _volume * pressure / energy;

        // The largest compressibility factor belongs to the gas. The sum of all three is 1 and their product is positive, so
        // either all are positive or two are negative. In both cases the largest lies farthest from zero.
        double largest = RealRoots.FarthestFromZero(-1, a - b - b * b, -a * b, isOnlyRoot: out _);
        return pressure / ((largest > 0 ? largest : 1) * energy);
    }
}
