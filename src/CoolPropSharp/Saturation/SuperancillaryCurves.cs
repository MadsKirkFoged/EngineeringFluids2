using CoolPropSharp.Numerics;

namespace CoolPropSharp.Saturation;

/// <summary>
/// The saturation curve of a pure fluid as Chebyshev series in temperature. They reproduce the exact solution of the
/// equation of state to about 12 digits, so no iteration for phase equilibrium is needed.
/// </summary>
/// <remarks>
/// Method: I. H. Bell and B. K. Alpert, Int. J. Thermophys. 42 (2021) 75. The critical point is that of the equation of
/// state itself, where the first two derivatives of pressure with respect to density vanish. It differs slightly
/// from the published critical point.
/// </remarks>
internal sealed class SuperancillaryCurves
{
    /// <summary>
    /// How far, in K, the curves are continued below their lowest temperature, which is only a rounded number.
    /// </summary>
    private const double AllowedExtrapolation = 0.1;

    /// <summary>
    /// For water and a few other fluids the curves end a rounding error below the published critical point: at 647.0959999999873 K
    /// instead of 647.096 K. Up to this fraction above the end, a temperature or a pressure means the critical point. Most other
    /// curves end further below, and a larger fraction would hide real differences.
    /// </summary>
    private const double RoundingAtCriticalPoint = 1e-12;

    /// <param name="pressure">Saturation pressure in Pa as a function of temperature in K.</param>
    /// <param name="liquidDensity">Density of the saturated liquid in mol/m3.</param>
    /// <param name="vapourDensity">Density of the saturated vapour in mol/m3.</param>
    /// <param name="criticalTemperature">Critical temperature of the equation of state in K.</param>
    /// <param name="criticalDensity">Critical density of the equation of state in mol/m3.</param>
    /// <param name="caloricEquations">The equation of state, for enthalpy, entropy and internal energy.</param>
    public SuperancillaryCurves(
        ChebyshevCurve pressure,
        ChebyshevCurve liquidDensity,
        ChebyshevCurve vapourDensity,
        double criticalTemperature,
        double criticalDensity,
        CaloricEquations caloricEquations)
    {
        Pressure = pressure;
        Liquid = new SaturatedPhaseCurves(liquidDensity, caloricEquations);
        Vapour = new SaturatedPhaseCurves(vapourDensity, caloricEquations);
        CriticalTemperature = criticalTemperature;
        CriticalDensity = criticalDensity;
        CriticalPressure = pressure.At(pressure.Upper);
        LowestPressure = pressure.At(pressure.Lower);
    }

    /// <summary>Saturation pressure in Pa as a function of temperature in K.</summary>
    public ChebyshevCurve Pressure { get; }

    /// <summary>Properties of the saturated liquid.</summary>
    public SaturatedPhaseCurves Liquid { get; }

    /// <summary>Properties of the saturated vapour.</summary>
    public SaturatedPhaseCurves Vapour { get; }

    /// <summary>Critical temperature in K.</summary>
    public double CriticalTemperature { get; }

    /// <summary>Critical density in mol/m3.</summary>
    public double CriticalDensity { get; }

    /// <summary>Critical pressure in Pa.</summary>
    public double CriticalPressure { get; }

    /// <summary>The temperature in K where the curves start, usually that of the triple point.</summary>
    public double LowestTemperature => Pressure.Lower;

    /// <summary>The saturation pressure in Pa at <see cref="LowestTemperature"/>.</summary>
    public double LowestPressure { get; }

    /// <summary>Returns liquid and vapour in equilibrium at a temperature in K.</summary>
    /// <exception cref="OutOfRangeException">There is no equilibrium at this temperature.</exception>
    public SaturationPoint AtTemperature(double temperature)
    {
        double lowest = LowestTemperature - AllowedExtrapolation;
        temperature = WithoutRounding(temperature, CriticalTemperature);
        if (!(temperature >= lowest && temperature <= CriticalTemperature))
        {
            throw new OutOfRangeException(
                $"There is no saturated state at {temperature} K. "
                + $"The saturation curve extends from {LowestTemperature} K to the critical point at "
                + $"{CriticalTemperature} K.");
        }

        return Extrapolate(temperature);
    }

    /// <summary>
    /// Evaluates the curves at any temperature in K, also below their range. There the result needs a check, because
    /// polynomials soon lead to nonsense such as a negative pressure.
    /// </summary>
    public SaturationPoint Extrapolate(double temperature) => new(
        temperature, Pressure.At(temperature), Liquid.Density.At(temperature), Vapour.Density.At(temperature));

    /// <summary>Returns liquid and vapour in equilibrium at a pressure in Pa.</summary>
    /// <exception cref="OutOfRangeException">There is no equilibrium at this pressure.</exception>
    public SaturationPoint AtPressure(double pressure)
    {
        pressure = WithoutRounding(pressure, CriticalPressure);
        double temperature = TemperatureAt(pressure) ?? throw new OutOfRangeException(
            $"There is no saturated state at {pressure} Pa. "
            + $"The saturation curve extends from {LowestPressure} Pa to the critical point at {CriticalPressure} Pa.");

        return new SaturationPoint(
            temperature, pressure, Liquid.Density.At(temperature), Vapour.Density.At(temperature));
    }

    private static double WithoutRounding(double value, double critical) =>
        value > critical && value <= critical * (1 + RoundingAtCriticalPoint) ? critical : value;

    private double? TemperatureAt(double pressure)
    {
        if (pressure < LowestPressure)
        {
            RootResult extrapolated = BracketedRoot.Brent(
                t => Pressure.At(t) - pressure, LowestTemperature - AllowedExtrapolation, LowestTemperature);
            return extrapolated.Found ? extrapolated.Root : null;
        }

        // A saturation pressure rises with temperature, so one result is expected. Only the curve of propylene glycol
        // falls at first, below 217 K and 3e-8 Pa, where it is no more than the rounding error of its fit.
        return Pressure.FindHighest(pressure);
    }
}
