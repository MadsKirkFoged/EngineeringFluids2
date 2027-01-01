using CoolPropSharp.Numerics;

namespace CoolPropSharp.Saturation;

/// <summary>
/// One equation of a melting line, valid between two temperatures. A line has several parts when the
/// solid changes its crystal structure, as ice does.
/// </summary>
internal abstract class MeltingLinePart
{
    private readonly double _startTemperature;
    private readonly double _endTemperature;

    // Every search on the melting line asks for the ends, so their pressures are calculated only once.
    private readonly Lazy<MeltingPoint> _start;
    private readonly Lazy<MeltingPoint> _end;

    /// <param name="startTemperature">Temperature in K at the end with the lower pressure.</param>
    /// <param name="endTemperature">
    /// Temperature in K at the end with the higher pressure. It is below the start temperature for ordinary ice,
    /// which melts at a lower temperature under pressure.
    /// </param>
    protected MeltingLinePart(double startTemperature, double endTemperature)
    {
        _startTemperature = startTemperature;
        _endTemperature = endTemperature;
        _start = new Lazy<MeltingPoint>(() => new MeltingPoint(startTemperature, PressureAt(startTemperature)));
        _end = new Lazy<MeltingPoint>(() => new MeltingPoint(endTemperature, PressureAt(endTemperature)));
    }

    /// <summary>The end with the lower pressure.</summary>
    public MeltingPoint Start => _start.Value;

    /// <summary>The end with the higher pressure.</summary>
    public MeltingPoint End => _end.Value;

    /// <summary>The melting pressure in Pa. The range of the equation is not checked.</summary>
    public abstract double PressureAt(double temperature);

    /// <summary>The melting temperature in K, or null when this part does not apply at the pressure.</summary>
    public virtual double? TemperatureAt(double pressure)
    {
        if (!(pressure >= Start.Pressure && pressure <= End.Pressure))
        {
            return null;
        }

        return BracketedRoot
            .Brent(temperature => PressureAt(temperature) - pressure, _startTemperature, _endTemperature)
            .Require($"the melting temperature at {pressure} Pa");
    }
}
