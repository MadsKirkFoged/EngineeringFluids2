using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.PureFluids;

/// <summary>The borders of the solid of a pure fluid: the melting line and the sublimation line.</summary>
/// <remarks>
/// The melting line of the fluid's own data file comes first, and it is also a limit for all states of the fluid. Lines from
/// <see cref="SolidLinesFile"/> only answer questions about the solid.
/// </remarks>
internal sealed class SolidLimits
{
    /// <summary>
    /// In Pa/K. The melting pressure of these substances rises faster than this with temperature. The flattest known lines are
    /// those of sulfur hexafluoride with 1.6 MPa/K and of cyclohexane with 1.9 MPa/K.
    /// </summary>
    private const double FlattestMeltingSlope = 1e6;

    /// <summary>Helium has no triple point with its solid. It stays liquid down to 0 K below 2.5 MPa.</summary>
    private const string HeliumCasNumber = "7440-59-7";

    private readonly FluidData _data;
    private readonly double _tripleTemperature;
    private readonly double _triplePressure;
    private readonly Lazy<MeltingLine?> _meltingLine;
    private readonly Lazy<SublimationLine?> _sublimationLine;

    /// <param name="data">The data of the fluid.</param>
    /// <param name="ownMeltingLine">The melting line of the fluid file, or null when it has none.</param>
    /// <param name="limits">For the triple point.</param>
    public SolidLimits(FluidData data, MeltingLine? ownMeltingLine, FluidLimits limits)
    {
        _data = data;
        _tripleTemperature = limits.TripleTemperature;
        _triplePressure = limits.TriplePressure;
        _meltingLine = new(() => ownMeltingLine
            ?? (data.Added?.SolidLines?.MeltingLine is { } line ? SaturationFactory.CreateMeltingLine(line) : null));
        _sublimationLine = new(() =>
            data.Added?.SolidLines?.SublimationLine is { } line ? SaturationFactory.CreateSublimationLine(line) : null);
    }

    /// <summary>The melting line, or null when it is not known.</summary>
    public MeltingLine? MeltingLine => _meltingLine.Value;

    /// <summary>The sublimation line, or null when it is not known.</summary>
    public SublimationLine? SublimationLine => _sublimationLine.Value;

    /// <summary>Tells whether the substance is solid.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="OutOfRangeException">The lines do not reach this state, or an input is not a number.</exception>
    /// <exception cref="PropertyNotAvailableException">The line that would decide is not known.</exception>
    public bool IsSolidAt(double temperature, double pressure)
    {
        if (!(temperature > 0 && double.IsFinite(temperature) && pressure > 0 && double.IsFinite(pressure)))
        {
            throw new OutOfRangeException(
                $"Temperature and pressure must be positive numbers, but they are {temperature} K and {pressure} Pa.");
        }

        if (MeltingLine is { } melting && pressure > melting.Start.Pressure)
        {
            return temperature < melting.TemperatureAt(pressure);
        }

        if (_data.Identity.CasNumber == HeliumCasNumber)
        {
            return false;
        }

        return temperature < _tripleTemperature
            ? IsSolidBelowTriplePoint(temperature, pressure)
            : IsSolidAboveTriplePoint(temperature, pressure);
    }

    /// <summary>
    /// Here the melting line is not known, or it begins at a higher pressure. The solid can only exist when the pressure has
    /// raised its melting temperature enough.
    /// </summary>
    private bool IsSolidAboveTriplePoint(double temperature, double pressure)
    {
        double highestMeltingTemperature = _tripleTemperature + (pressure / FlattestMeltingSlope);
        return pressure > _triplePressure && temperature < highestMeltingTemperature
            ? throw new PropertyNotAvailableException(
                $"It is not known whether {_data.Identity.Name} is solid at {temperature} K and {pressure} Pa, because there is no "
                + $"equation for its melting line at this pressure.")
            : false;
    }

    /// <summary>
    /// The lowest temperature of an equation of state is not always a triple point. Only a known line of the solid tells that it is.
    /// </summary>
    private bool IsSolidBelowTriplePoint(double temperature, double pressure)
    {
        if (pressure > _triplePressure && (MeltingLine is not null || SublimationLine is not null))
        {
            return true;
        }

        if (SublimationLine is not { } line)
        {
            throw new PropertyNotAvailableException(
                $"It is not known whether {_data.Identity.Name} is solid at {temperature} K and {pressure} Pa, because there is no "
                + $"equation for its sublimation line.");
        }

        // The vapour pressure of a colder solid is lower still.
        bool isBeyondColdEnd = temperature < line.LowestTemperature && pressure > line.PressureAt(line.LowestTemperature);
        return isBeyondColdEnd || pressure > line.PressureAt(Math.Min(temperature, line.HighestTemperature));
    }
}
