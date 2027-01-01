namespace CoolPropSharp.Saturation;

/// <summary>The line in the pressure-temperature diagram on which a solid and its vapour are in equilibrium.</summary>
/// <remarks>
/// It ends at the triple point. Its equation comes from another publication than the equation of state, so the pressure there
/// differs from the triple-point pressure of the fluid, by 2.8 % at most.
/// </remarks>
internal sealed class SublimationLine
{
    private readonly SublimationLinePart[] _parts;

    /// <param name="parts">The parts in order of rising temperature, at least one.</param>
    public SublimationLine(IEnumerable<SublimationLinePart> parts)
    {
        _parts = [.. parts];
    }

    /// <summary>The lowest temperature of the equations in K.</summary>
    public double LowestTemperature => _parts[0].LowestTemperature;

    /// <summary>The highest temperature of the equations in K, that of the triple point.</summary>
    public double HighestTemperature => _parts[^1].HighestTemperature;

    /// <summary>The pressure in Pa at <see cref="HighestTemperature"/>.</summary>
    public double HighestPressure => _parts[^1].HighestPressure;

    /// <summary>Returns the pressure in Pa of the vapour over the solid at a temperature in K.</summary>
    /// <exception cref="OutOfRangeException">The line does not reach this temperature.</exception>
    public double PressureAt(double temperature)
    {
        if (temperature >= LowestTemperature && temperature <= HighestTemperature)
        {
            return _parts.First(part => temperature <= part.HighestTemperature).PressureAt(temperature);
        }

        throw new OutOfRangeException(
            $"There is no sublimation pressure at {temperature} K. "
            + $"The sublimation line extends from {LowestTemperature} K to {HighestTemperature} K.");
    }

    /// <summary>Returns the temperature in K at which the solid evaporates at a pressure in Pa.</summary>
    /// <exception cref="OutOfRangeException">The line does not reach this pressure.</exception>
    public double TemperatureAt(double pressure)
    {
        double lowest = _parts[0].LowestPressure;
        if (!(pressure >= lowest && pressure <= HighestPressure))
        {
            throw new OutOfRangeException(
                $"There is no sublimation temperature at {pressure} Pa. "
                + $"The sublimation line extends from {lowest} Pa to {HighestPressure} Pa.");
        }

        // Two parts do not meet exactly. A pressure in the small gap between them belongs to the temperature of the gap.
        SublimationLinePart part = _parts.First(part => pressure <= part.HighestPressure);
        return pressure < part.LowestPressure ? part.LowestTemperature : part.TemperatureAt(pressure);
    }
}
