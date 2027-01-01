using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.PureFluids.Equilibrium;

/// <summary>Saturation of a pure fluid from superancillary functions. Nothing has to be iterated.</summary>
/// <param name="equation">The equation of state.</param>
/// <param name="limits">Its range.</param>
/// <param name="curves">The superancillary functions.</param>
/// <param name="checksExtrapolation">
/// Whether an extrapolated state has to be an equilibrium. Without this check the curves are used as they are.
/// </param>
internal sealed class FittedSaturation(
    EquationOfState equation, FluidLimits limits, SuperancillaryCurves curves, bool checksExtrapolation)
    : SaturationCurve(equation, limits)
{
    /// <summary>Two results closer than this, in K, are the same one, found on both sides of a joint.</summary>
    private const double SameTemperature = 1e-6;

    /// <summary>
    /// Largest difference of g / (R·T) between liquid and vapour in an extrapolated state. It is about the relative
    /// error of the vapour pressure.
    /// </summary>
    private const double LargestGibbsDifference = 1e-4;

    /// <summary>Factor between the temperatures that are tried below the range of the curves.</summary>
    private const double ExtrapolationStep = 0.99;

    /// <inheritdoc/>
    /// <remarks>
    /// Below the triple point the curves describe a liquid that is colder than its freezing point, such as supercooled
    /// water. They are only fitted above it, so the equation of state has to confirm that liquid and vapour are in
    /// equilibrium. The original does not check this: see 03-17.5 in docs/DIFFERENCES.md.
    /// </remarks>
    public override bool Covers(double temperature)
    {
        if (temperature >= curves.LowestTemperature)
        {
            return temperature <= curves.CriticalTemperature;
        }

        if (base.Covers(temperature))
        {
            return true;
        }

        SaturationPoint point = curves.Extrapolate(temperature);
        bool isPossible = temperature > 0
            && point.Pressure > 0
            && point.VapourDensity > 0
            && point.LiquidDensity > Limits.CriticalDensity;
        return isPossible && (!checksExtrapolation || IsEquilibrium(point));
    }

    /// <inheritdoc/>
    public override SaturatedPhases AtTemperature(double temperature) =>
        temperature < curves.LowestTemperature && Covers(temperature)
            ? ToPhases(curves.Extrapolate(temperature))
            : ToPhases(curves.AtTemperature(temperature));

    /// <inheritdoc/>
    public override (double Bubble, double Dew) PressuresAt(double temperature)
    {
        if (!(temperature >= curves.LowestTemperature && temperature <= curves.CriticalTemperature))
        {
            return base.PressuresAt(temperature);
        }

        double pressure = curves.Pressure.At(temperature);
        return (pressure, pressure);
    }

    /// <inheritdoc/>
    public override SaturatedPhases AtPressure(double pressure) =>
        pressure < curves.LowestPressure && ExtrapolatedTemperature(pressure) is { } temperature
            ? ToPhases(curves.Extrapolate(temperature) with { Pressure = pressure })
            : ToPhases(curves.AtPressure(pressure));

    /// <inheritdoc/>
    public override IReadOnlyList<SaturatedPhases> Find(Property property, double value, double quality)
    {
        SaturatedPhaseCurves? phase = quality switch
        {
            0 => curves.Liquid,
            1 => curves.Vapour,
            _ => null,
        };
        ChebyshevCurve? curve = property switch
        {
            Property.MolarDensity => phase?.Density,
            Property.MolarEnthalpy => phase?.Enthalpy,
            Property.MolarEntropy => phase?.Entropy,
            _ => null,
        };
        if (curve is null)
        {
            return base.Find(property, value, quality);
        }

        var distinct = new List<double>();
        foreach (double temperature in curve.FindAll(value).Order())
        {
            if (distinct.Count == 0 || temperature - distinct[^1] > SameTemperature)
            {
                distinct.Add(temperature);
            }
        }

        return [.. distinct.Select(AtTemperature)];
    }

    private bool IsEquilibrium(SaturationPoint point)
    {
        double liquid = Equation.At(point.Temperature, point.LiquidDensity).GibbsEnergy;
        double vapour = Equation.At(point.Temperature, point.VapourDensity).GibbsEnergy;
        double difference = (vapour - liquid) / (Equation.GasConstant * point.Temperature);
        return Math.Abs(difference) <= LargestGibbsDifference;
    }

    /// <summary>
    /// Returns the temperature in K below the range of the curves that belongs to a pressure in Pa, or null when the
    /// curves cannot be continued so far.
    /// </summary>
    private double? ExtrapolatedTemperature(double pressure)
    {
        double PressureAt(double temperature) => curves.Extrapolate(temperature).Pressure;

        double warm = curves.LowestTemperature;
        double cold = ExtrapolationStep * warm;

        // Far below its range the continued curve can stop falling before it reaches the pressure. Then there is no temperature.
        while (Covers(cold) && PressureAt(cold) > pressure && PressureAt(cold) < PressureAt(warm))
        {
            (warm, cold) = (cold, ExtrapolationStep * cold);
        }

        RootResult root = BracketedRoot.Brent(t => PressureAt(t) - pressure, cold, warm);
        return root.Found && Covers(root.Root) ? root.Root : null;
    }

    private static SaturatedPhases ToPhases(SaturationPoint point) =>
        SaturatedPhases.At(point.Temperature, point.Pressure, point.LiquidDensity, point.VapourDensity);
}
