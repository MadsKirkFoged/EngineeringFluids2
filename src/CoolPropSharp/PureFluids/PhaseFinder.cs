using CoolPropSharp.PureFluids.Equilibrium;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.PureFluids;

/// <summary>Tells the phase of a fluid at a temperature and a pressure, and refuses solids.</summary>
/// <param name="limits">Critical point and range.</param>
/// <param name="saturation">The saturation curve.</param>
/// <param name="meltingLine">The melting line, or null when it is not known.</param>
/// <param name="isFitted">Whether the saturation curve comes from superancillary functions.</param>
/// <param name="isBlend">Whether the fluid is a blend, which boils over a range of pressures.</param>
/// <param name="checksLimits">
/// Whether temperatures below the melting line or the lowest temperature are refused.
/// </param>
internal sealed class PhaseFinder(
    FluidLimits limits,
    SaturationCurve saturation,
    MeltingLine? meltingLine,
    bool isFitted,
    bool isBlend,
    bool checksLimits)
{
    /// <summary>
    /// So close to saturation, as a fraction of the pressure, rounding would decide between liquid and gas.
    /// </summary>
    private const double SaturationMargin = 1e-6;

    /// <summary>The triple-point pressure is only accurate to this fraction.</summary>
    private const double TriplePressureMargin = 1e-4;

    /// <summary>In Pa. Most calculations stay below it. See <see cref="FindOrdinaryPressure"/>.</summary>
    private readonly double _ordinaryPressure = FindOrdinaryPressure(limits, meltingLine);

    /// <summary>In K. Above it no solid exists at an ordinary pressure. Null when the melting line is not known.</summary>
    private readonly double? _warmestSolid = meltingLine?.HighestTemperatureUpTo(FindOrdinaryPressure(limits, meltingLine));

    /// <summary>
    /// Whether the pressure is on the saturation curve, where a fluid can be liquid, gas or both.
    /// </summary>
    public bool CanBoilAt(double pressure) =>
        pressure <= limits.HighestSaturationPressure && !IsBelowTriplePoint(pressure);

    /// <summary>Whether a fluid of this pressure is always a gas.</summary>
    public bool IsBelowTriplePoint(double pressure) => pressure < limits.TriplePressure * (1 - TriplePressureMargin);

    /// <summary>
    /// Returns the lowest temperature in K at which a dense fluid of this pressure is a liquid.
    /// </summary>
    public double LowestLiquidTemperature(double pressure)
    {
        bool isOnMeltingLine = meltingLine is not null && pressure > meltingLine.Start.Pressure;
        double lowest = isOnMeltingLine ? meltingLine!.TemperatureAt(pressure) : limits.TripleTemperature;
        return lowest - FluidLimits.TemperatureMargin;
    }

    /// <summary>
    /// Whether a temperature is at least <see cref="LowestLiquidTemperature(double)"/>. Few fluids are so cold that the melting line
    /// has to be searched for the answer.
    /// </summary>
    /// <exception cref="OutOfRangeException">The melting line does not reach this pressure.</exception>
    public bool IsWarmEnoughForLiquid(double temperature, double pressure) =>
        (temperature > limits.TripleTemperature && IsWarmerThanSolids(temperature, pressure))
        || temperature >= LowestLiquidTemperature(pressure);

    /// <summary>Returns the lowest temperature in K at which the liquid exists at any pressure.</summary>
    public double LowestLiquidTemperature() =>
        Math.Min(meltingLine?.LowestTemperature ?? limits.TripleTemperature, limits.TripleTemperature)
        - FluidLimits.TemperatureMargin;

    /// <summary>Returns the phase, which is always a single one.</summary>
    /// <exception cref="OutOfRangeException">The fluid would be solid or partly solid.</exception>
    /// <exception cref="SolutionNotFoundException">
    /// Pressure and temperature are those of saturation, so they do not determine a state.
    /// </exception>
    public Phase PhaseAt(double temperature, double pressure)
    {
        if (pressure > limits.HighestSaturationPressure)
        {
            ThrowIfSolid(temperature, pressure);

            // The bubble curve of a blend ends slightly below its critical pressure. A fluid in between does not boil,
            // but it is not supercritical either.
            return (temperature > limits.CriticalTemperature, pressure > limits.CriticalPressure) switch
            {
                (true, true) => Phase.Supercritical,
                (true, false) => Phase.SupercriticalGas,
                (false, true) => Phase.SupercriticalLiquid,
                (false, false) => Phase.Liquid,
            };
        }

        if (temperature >= limits.CriticalTemperature)
        {
            // The highest pressure of the saturation curve of a blend lies above its critical pressure.
            return pressure > limits.CriticalPressure ? Phase.Supercritical : Phase.SupercriticalGas;
        }

        // At low temperatures the pressure changes so quickly with temperature that a comparison of temperatures is
        // more reliable. The limit is that of the original.
        double cold = 0.9 * limits.TripleTemperature + 0.1 * limits.HighestSaturationTemperature;
        return temperature < cold
            ? PhaseFromTemperatures(temperature, pressure)
            : PhaseFromPressures(temperature, pressure);
    }

    private Phase PhaseFromTemperatures(double temperature, double pressure)
    {
        if (IsBelowTriplePoint(pressure))
        {
            return temperature > limits.TripleTemperature || !checksLimits
                ? Phase.Gas
                : throw new OutOfRangeException(
                    $"There is neither liquid nor gas at {temperature} K and {pressure} Pa in this model. Below the "
                    + $"triple-point pressure of {limits.TriplePressure} Pa, the temperature must be above "
                    + $"{limits.TripleTemperature} K.");
        }

        SaturatedPhases phases = saturation.AtPressure(pressure);
        if (temperature > phases.Vapour.Temperature)
        {
            return Phase.Gas;
        }

        if (temperature < phases.Liquid.Temperature)
        {
            ThrowIfSolid(temperature, pressure);
            return Phase.Liquid;
        }

        throw Saturated(temperature, pressure);
    }

    private Phase PhaseFromPressures(double temperature, double pressure)
    {
        (double bubblePressure, double dewPressure) = saturation.PressuresAt(temperature);

        // The original uses no margin for blends, whose bubble and dew pressures are fits anyway.
        double margin = isBlend ? 0 : SaturationMargin;
        if (pressure < dewPressure && Math.Abs(dewPressure / pressure - 1) >= margin)
        {
            return Phase.Gas;
        }

        if (pressure > bubblePressure && Math.Abs(bubblePressure / pressure - 1) >= margin)
        {
            ThrowIfSolid(temperature, pressure);
            return Phase.Liquid;
        }

        // At the end of its curves a blend has a single density, so there is nothing to choose between.
        return !isBlend || HasDistinctPhases(temperature) ? throw Saturated(temperature, pressure) : Phase.Gas;
    }

    private bool HasDistinctPhases(double temperature)
    {
        SaturatedPhases phases = saturation.AtTemperature(temperature);
        return TwoPhaseProperties.AreDistinct(phases.Liquid.Density, phases.Vapour.Density);
    }

    /// <summary>
    /// Whether a fluid of an ordinary pressure is certainly not solid. This saves the search on the melting line for nearly all fluids.
    /// </summary>
    private bool IsWarmerThanSolids(double temperature, double pressure) =>
        temperature > _warmestSolid && pressure <= _ordinaryPressure;

    private void ThrowIfSolid(double temperature, double pressure)
    {
        if (IsWarmerThanSolids(temperature, pressure))
        {
            return;
        }

        if (checksLimits && LimitOfLiquid(pressure) is { } limit && temperature < limit - FluidLimits.TemperatureMargin)
        {
            throw new OutOfRangeException(
                InvariantText.Of($"At {pressure} Pa the temperature must be at least {limit} K, but it is {temperature} K. ")
                + (meltingLine is null
                    ? "This is the lowest temperature of the equation."
                    : "The fluid would freeze."));
        }
    }

    /// <summary>
    /// The highest pressure in Pa for which <see cref="ThrowIfSolid"/> may use the warmest solid. It must not be above the end of
    /// the melting line, because a pressure without a melting temperature is refused. For fluorine the line ends early.
    /// </summary>
    private static double FindOrdinaryPressure(FluidLimits limits, MeltingLine? meltingLine)
    {
        const double OrdinaryReducedPressure = 10; // Higher ones are rare, and for them the solid could be much warmer.
        return Math.Min(
            OrdinaryReducedPressure * limits.CriticalPressure, meltingLine?.End.Pressure ?? double.PositiveInfinity);
    }

    /// <summary>The lowest allowed temperature in K, or null when there is no limit.</summary>
    /// <remarks>
    /// Most fluids have no melting line. The original then accepts a liquid of any temperature, except where it needs a
    /// saturation state to find the phase and has no superancillary function for it.
    /// </remarks>
    private double? LimitOfLiquid(double pressure)
    {
        if (meltingLine is not null)
        {
            return pressure > meltingLine.Start.Pressure ? meltingLine.TemperatureAt(pressure) : null;
        }

        return isFitted || pressure > limits.HighestSaturationPressure ? null : limits.TripleTemperature;
    }

    private static AmbiguousStateException Saturated(double temperature, double pressure) => new(
        $"The fluid boils at {temperature} K and {pressure} Pa, so it can be liquid, vapour or both. "
        + $"Give the vapour quality together with either temperature or pressure.");
}
