using CoolPropSharp.Numerics;
using CoolPropSharp.PureFluids;
using CoolPropSharp.PureFluids.Equilibrium;

namespace CoolPropSharp.Cubics;

/// <summary>Finds liquid and vapour of a pure fluid in equilibrium with <see cref="SaturationTables"/>.</summary>
/// <param name="cubic">The equation of the fluid.</param>
/// <param name="tables">The tables for this form of equation.</param>
/// <param name="limits">
/// The range of the fluid. Its triple point stands for the lowest temperature of the tables, see
/// <see cref="LowestTemperature"/>.
/// </param>
internal sealed class CubicSaturation(CubicAtComposition cubic, SaturationTables tables, FluidLimits limits)
    : SaturationCurve(cubic.Equation, limits)
{
    /// <summary>
    /// A temperature or pressure above the critical one or below the lowest one by no more than this fraction is the end of
    /// the curve.
    /// </summary>
    private const double Rounding = 1e-10;

    private double Lowest => Limits.TripleTemperature;

    private double Highest => Limits.CriticalTemperature;

    /// <inheritdoc/>
    public override bool Covers(double temperature) => temperature >= Lowest && temperature <= Highest;

    /// <summary>
    /// The lowest temperature in K for which the tables can be used. For most fluids it is between 0.15 and 0.33 times the
    /// critical temperature.
    /// </summary>
    public static double LowestTemperature(
        CubicAtComposition cubic, SaturationTables tables, double criticalTemperature)
    {
        const double VeryCold = 0.01;
        return BracketedRoot.Toms748(
            temperature => ReducedTemperature(cubic, temperature, cubic.AttractionAt(temperature)) - tables.Lowest,
            VeryCold * criticalTemperature,
            criticalTemperature).Require("the lowest temperature of the saturation curve");
    }

    /// <summary>The vapour pressure in Pa, without the densities.</summary>
    public static double PressureAt(CubicAtComposition cubic, SaturationTables tables, double temperature)
    {
        double attraction = cubic.AttractionAt(temperature);
        double reduced = Math.Clamp(ReducedTemperature(cubic, temperature, attraction), tables.Lowest, tables.Highest);
        return tables.Pressure.At(reduced) * attraction / (cubic.Covolume * cubic.Covolume);
    }

    /// <summary>The vapour pressure in Pa at a temperature that the curve covers.</summary>
    public double PressureAt(double temperature) => PressureAt(cubic, tables, temperature);

    /// <inheritdoc/>
    public override SaturatedPhases AtTemperature(double temperature)
    {
        if (!(temperature >= Lowest * (1 - Rounding) && temperature <= Highest * (1 + Rounding)))
        {
            throw new OutOfRangeException(
                $"There is no saturation curve at {temperature} K. It reaches from {Lowest} K to the critical temperature of "
                + $"{Highest} K.");
        }

        return At(temperature, PressureAt(cubic, tables, temperature));
    }

    /// <inheritdoc/>
    public override SaturatedPhases AtPressure(double pressure)
    {
        double temperature = TemperatureAt(pressure);
        return At(temperature, pressure);
    }

    /// <inheritdoc/>
    protected override SearchPath PathFor(double quality) => new(Lowest, Highest, AtTemperature);

    /// <summary>The boiling temperature in K at a pressure in Pa.</summary>
    private double TemperatureAt(double pressure)
    {
        if (!(pressure >= Limits.TriplePressure * (1 - Rounding) && pressure <= Limits.CriticalPressure * (1 + Rounding)))
        {
            throw new OutOfRangeException(
                $"There is no saturation curve at {pressure} Pa. It reaches from {Limits.TriplePressure} Pa to the critical "
                + $"pressure of {Limits.CriticalPressure} Pa.");
        }

        double logarithm = Math.Log(pressure);
        double atLowest = Math.Log(Limits.TriplePressure);
        double atHighest = Math.Log(Limits.CriticalPressure);
        if (Math.Abs(logarithm - atHighest) <= Rounding)
        {
            return Highest;
        }

        // The logarithm of the vapour pressure is nearly a straight line over 1/T, so the search starts on the line between the
        // ends of the curve. The unknown is -1/T, with which the pressure rises.
        double share = (logarithm - atLowest) / (atHighest - atLowest);
        RisingRoot root = RisingFunction.FindRoot(
            negativeInverse =>
            {
                (double found, double slope) = LogarithmOfPressureAt(-1 / negativeInverse);
                return (found - logarithm, slope);
            },
            -1 / Lowest,
            -1 / Highest,
            -(1 - share) / Lowest - share / Highest,
            residualTolerance: 1e-13);
        return -1 / root.X;
    }

    /// <summary>The logarithm of the vapour pressure, and its slope with respect to -1/T.</summary>
    private (double Value, double Slope) LogarithmOfPressureAt(double temperature)
    {
        (double attraction, double slope) = cubic.AttractionWithSlopeAt(temperature);
        double reduced = Math.Clamp(ReducedTemperature(cubic, temperature, attraction), tables.Lowest, tables.Highest);
        double pressure = tables.Pressure.At(reduced);

        // From p = (p·b²/a)·a/b², where the first factor is a function of R·T·b/a. T·d/dT is the derivative by ln T.
        double slopeOfAttraction = temperature * slope / attraction;
        double slopeOfReduced = reduced * (1 - slopeOfAttraction);
        double byLogarithmOfTemperature = tables.PressureSlope.At(reduced) / pressure * slopeOfReduced + slopeOfAttraction;
        return (Math.Log(pressure * attraction / (cubic.Covolume * cubic.Covolume)), temperature * byLogarithmOfTemperature);
    }

    private SaturatedPhases At(double temperature, double pressure)
    {
        double attraction = cubic.AttractionAt(temperature);
        double reduced = Math.Clamp(ReducedTemperature(cubic, temperature, attraction), tables.Lowest, tables.Highest);
        return SaturatedPhases.At(
            temperature, pressure, Translate(tables.LiquidDensity.At(reduced)), Translate(tables.VapourDensity.At(reduced)));
    }

    /// <summary>From rho·b without volume translation to rho in mol/m³ with it.</summary>
    private double Translate(double reducedDensity) => 1 / (cubic.Covolume / reducedDensity - cubic.Translation);

    /// <summary>R·T·b/a(T), on which the tables depend.</summary>
    private static double ReducedTemperature(CubicAtComposition cubic, double temperature, double attraction) =>
        cubic.Equation.GasConstant * temperature * cubic.Covolume / attraction;
}
