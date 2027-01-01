namespace CoolPropSharp.Saturation;

/// <summary>The line in the pressure-temperature diagram on which a liquid and its solid are in equilibrium.</summary>
internal sealed class MeltingLine
{
    private readonly MeltingLinePart[] _parts;

    /// <param name="parts">The parts in order of rising pressure.</param>
    public MeltingLine(IEnumerable<MeltingLinePart> parts)
    {
        _parts = parts.ToArray();
        if (_parts.Length == 0)
        {
            throw new ArgumentException("A melting line needs at least one part.", nameof(parts));
        }

        Start = _parts[0].Start;
        End = _parts[^1].End;
        LowestTemperature = _parts.Min(part => Math.Min(part.Start.Temperature, part.End.Temperature));
    }

    /// <summary>The point with the lowest pressure, usually the triple point.</summary>
    public MeltingPoint Start { get; }

    /// <summary>The point with the highest pressure for which the equations are valid.</summary>
    public MeltingPoint End { get; }

    /// <summary>
    /// The lowest temperature in K at which the liquid can exist. For water this is not the triple point but the
    /// point where ordinary ice, ice III and liquid meet, at 251.165 K.
    /// </summary>
    public double LowestTemperature { get; }

    /// <summary>Returns the melting pressure in Pa at a temperature in K.</summary>
    /// <remarks>
    /// Water and heavy water have two melting pressures below their triple point: one of ordinary ice and one of a
    /// denser form of ice. Like the original, this method returns the higher one.
    /// </remarks>
    /// <exception cref="OutOfRangeException">The melting line does not reach this temperature.</exception>
    public double PressureAt(double temperature)
    {
        foreach (MeltingLinePart part in _parts)
        {
            // False for a part that runs towards lower temperatures, which is how ordinary ice is left out.
            if (part.Start.Temperature <= temperature && temperature <= part.End.Temperature)
            {
                return part.PressureAt(temperature);
            }
        }

        throw new OutOfRangeException(
            $"There is no melting pressure at {temperature} K. "
            + $"The melting line extends from {LowestTemperature} K to {End.Temperature} K.");
    }

    /// <summary>Returns the melting temperature in K at a pressure in Pa.</summary>
    /// <exception cref="OutOfRangeException">The melting line does not reach this pressure.</exception>
    public double TemperatureAt(double pressure)
    {
        foreach (MeltingLinePart part in _parts)
        {
            if (part.TemperatureAt(pressure) is { } temperature)
            {
                return temperature;
            }
        }

        if (pressure >= Start.Pressure && pressure <= End.Pressure)
        {
            return NearestEnd(pressure).Temperature;
        }

        throw new OutOfRangeException(
            $"There is no melting temperature at {pressure} Pa. "
            + $"The melting line extends from {Start.Pressure} Pa to {End.Pressure} Pa.");
    }

    /// <summary>
    /// Returns the highest temperature in K at which the solid exists at any pressure up to the given one. A fluid that is
    /// warmer is certainly not solid, and no melting temperature has to be calculated for it.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    public double HighestTemperatureUpTo(double pressure)
    {
        double highest = Start.Temperature;
        foreach (MeltingLinePart part in _parts.Where(part => part.Start.Pressure <= pressure))
        {
            double last = pressure < part.End.Pressure ? TemperatureAt(pressure) : part.End.Temperature;
            highest = Math.Max(highest, Math.Max(part.Start.Temperature, last));
        }

        return highest;
    }

    /// <summary>
    /// The end of a part that lies closest to a pressure which no part covers. The parts for heavy water miss each
    /// other by up to 21 kPa, because their coefficients are rounded. The original fails for a pressure in such a
    /// gap, and for hydrogen also at the very end of the line. Listed in docs/DIFFERENCES.md.
    /// </summary>
    private MeltingPoint NearestEnd(double pressure) =>
        _parts.SelectMany(part => new[] { part.Start, part.End }).MinBy(point => Math.Abs(point.Pressure - pressure));
}
