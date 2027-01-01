using CoolPropSharp.Numerics;
using static CoolPropSharp.HumidAir.HumidAirConstants;

namespace CoolPropSharp.HumidAir;

/// <summary>
/// Saturated air holds a little more water than the vapour pressure of pure water suggests. The enhancement factor f
/// says how much: the partial pressure of water in saturated air is f times the vapour pressure of pure water.
/// </summary>
/// <remarks>
/// <para>
/// In equilibrium the fugacity of water is the same in the air and in the liquid or ice. Three effects make f larger
/// than 1: the pressure of the air compresses the condensed water, air dissolves in it, and in the gas the molecules of
/// air attract those of water. This is equation 3.25 of ASHRAE RP-1485, see
/// <see cref="CrossVirialCoefficients"/> for the source.
/// </para>
/// <para>
/// In the formulas, "a" is air and "w" is water. x is the mole fraction of air and y that of water in saturated air,
/// and P is p / (R·T).
/// </para>
/// </remarks>
internal sealed class EnhancementFactor
{
    /// <summary>The search ends with the step from a point where the equation is fulfilled this well.</summary>
    private const double Tolerance = 1e-10;

    private readonly double _pressure;
    private readonly CondensedPhase _condensed;

    /// <summary>p / (R·T) in mol/m³, for the total pressure and for the vapour pressure of pure water.</summary>
    private readonly (double Total, double Vapour) _density;

    private readonly (double AA, double AW, double WW) _b;
    private readonly (double AAA, double AAW, double AWW, double WWW) _c;

    private EnhancementFactor(Conditions conditions)
    {
        double energy = GasConstantOfWater * conditions.Temperature;
        CrossVirialCoefficients cross = conditions.CrossVirials;
        _pressure = conditions.Pressure;
        _condensed = conditions.Condensed;
        _density = (conditions.Pressure / energy, _condensed.VapourPressure / energy);
        _b = (conditions.Air.SecondVirial.Value, cross.AirWater.Value, conditions.Water.SecondVirial.Value);
        _c = (conditions.Air.ThirdVirial.Value, cross.AirAirWater.Value, cross.AirWaterWater.Value,
            conditions.Water.ThirdVirial.Value);
    }

    /// <summary>Returns f, which is never less than 1.</summary>
    /// <remarks>
    /// Above the boiling temperature no air is saturated. The equation can still be solved there and is needed for
    /// the definition of the relative humidity. Where it has no solution, f is 1.
    /// </remarks>
    public static double At(Conditions conditions)
    {
        var equation = new EnhancementFactor(conditions);

        RootResult factor = RootNearGuess.Secant(
            f => Math.Log(f) - equation.LogarithmFor(f), start: 1, firstStep: 1e-6, Tolerance);
        return factor.Found ? Math.Max(1, factor.Root) : 1;
    }

    /// <summary>
    /// The right side of the equation ln f = ..., in which f appears again through the mole fractions.
    /// </summary>
    private double LogarithmFor(double f)
    {
        double y = f * _condensed.VapourPressure / _pressure;
        double x = 1 - y;
        return CompressionOfCondensedWater()
            + Math.Log(1 - _condensed.AirSolubility * x * _pressure)
            + SecondCoefficients(x)
            + ThirdCoefficients(x, y)
            + ProductsOfSecondCoefficients(x, y);
    }

    /// <summary>The integral of v·dp / (R·T) from the vapour pressure to the total pressure.</summary>
    private double CompressionOfCondensedWater()
    {
        double excess = _pressure - _condensed.VapourPressure;
        return _condensed.MolarVolume * (_density.Total - _density.Vapour)
            * (1 - _condensed.Compressibility * excess / 2);
    }

    private double SecondCoefficients(double x)
    {
        (double total, double vapour) = _density;
        return x * x * total * (_b.AA - 2 * _b.AW + _b.WW) - (total - vapour) * _b.WW;
    }

    private double ThirdCoefficients(double x, double y)
    {
        (double total, double vapour) = _density;
        double air = x * x * x * _c.AAA + 1.5 * x * x * (1 - 2 * x) * _c.AAW - 3 * x * x * y * _c.AWW;
        double water = ((3 - 2 * y) * y * y * total * total - vapour * vapour) / 2;
        return total * total * air - water * _c.WWW;
    }

    private double ProductsOfSecondCoefficients(double x, double y)
    {
        (double total, double vapour) = _density;
        double mixed = -y * (3 * y - 2) * _b.AA * _b.WW
            - 2 * x * (3 * y - 1) * _b.AA * _b.AW
            + 6 * y * y * _b.WW * _b.AW
            - 1.5 * x * x * _b.AA * _b.AA
            - 2 * y * (3 * y - 2) * _b.AW * _b.AW;
        double water = (vapour * vapour - (4 - 3 * y) * y * y * y * total * total) / 2;
        return x * x * total * total * mixed - water * _b.WW * _b.WW;
    }
}
