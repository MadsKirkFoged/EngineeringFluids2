namespace CoolPropSharp.Incompressible;

/// <summary>The conditions at which a liquid of one composition exists, and at which its fits are valid.</summary>
internal sealed class LiquidRange
{
    /// <summary>
    /// In K. A temperature that is this little outside of a range is the end of the range with a rounding error. So -50 + 273.15 is
    /// 223.14999999999998, a little less than 223.15.
    /// </summary>
    private const double Rounding = 1e-9;

    private readonly LiquidData _data;
    private readonly string _label;
    private readonly Func<double, double>? _vapourPressure;

    /// <param name="data">The liquid.</param>
    /// <param name="label">How messages call it, for example "MEG with 30 % by mass".</param>
    /// <param name="fraction">Its composition.</param>
    public LiquidRange(LiquidData data, string label, double fraction)
    {
        _data = data;
        _label = label;
        _vapourPressure = data.VapourPressure?.AtFraction(fraction);
        FreezingTemperature = data.FreezingTemperature?.Invoke(fraction);
    }

    /// <summary>In K, or null when it is not known. That is the case for all pure liquids.</summary>
    public double? FreezingTemperature { get; }

    /// <summary>Lowest temperature of the data in K. The liquid may be frozen there.</summary>
    public double LowestTemperatureOfData => _data.MinimumTemperature;

    /// <summary>Lowest temperature of the liquid in K.</summary>
    public double LowestTemperature => Math.Max(LowestTemperatureOfData, FreezingTemperature ?? 0);

    /// <summary>In K.</summary>
    public double HighestTemperature => _data.MaximumTemperature;

    /// <summary>Whether it freezes above its highest temperature. No liquid of the library does.</summary>
    public bool IsAlwaysFrozen => LowestTemperature >= HighestTemperature;

    /// <summary>Returns the pressure in Pa at which the liquid boils.</summary>
    /// <exception cref="PropertyNotAvailableException">There is no fit, or none for this temperature.</exception>
    public double VapourPressureAt(double temperature)
    {
        if (_vapourPressure is null)
        {
            throw new PropertyNotAvailableException($"The vapour pressure of {_label} is not known.");
        }

        return temperature >= _data.VapourPressureStart - Rounding
            ? _vapourPressure(temperature)
            : throw new PropertyNotAvailableException(
                $"The vapour pressure of {_label} is only known from {_data.VapourPressureStart:G8} K on, "
                + $"not at {temperature:G8} K.");
    }

    /// <summary>
    /// Returns a sentence that says why the liquid does not exist at a condition, or null when it does.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public string? FindProblem(double temperature, double pressure)
    {
        if (!double.IsFinite(temperature) || !double.IsFinite(pressure) || pressure < 0)
        {
            return InvariantText.Of($"A liquid cannot have {temperature:G8} K and {pressure:G8} Pa.");
        }

        if (temperature > HighestTemperature + Rounding)
        {
            return InvariantText.Of($"{temperature:G8} K is too hot for {_label}. Its data end at {HighestTemperature:G8} K.");
        }

        // The freezing point says more than the lowest temperature, so it is mentioned first.
        if (FreezingTemperature is { } freezing && temperature < freezing - Rounding)
        {
            return InvariantText.Of($"{_label} is frozen at {temperature:G8} K. It freezes at {freezing:G8} K.");
        }

        if (temperature < _data.MinimumTemperature - Rounding)
        {
            return InvariantText.Of($"{temperature:G8} K is too cold for {_label}. "
                + $"Its data begin at {_data.MinimumTemperature:G8} K.");
        }

        return BoilingPressure(temperature) is { } boiling && pressure < boiling
            ? InvariantText.Of($"{_label} is no liquid at {temperature:G8} K and {pressure:G8} Pa, because it boils below "
                + $"{boiling:G8} Pa.")
            : null;
    }

    /// <summary>
    /// Null where nothing is known about boiling. Then every pressure is accepted. That includes the first temperature of the vapour
    /// pressure, as in the original.
    /// </summary>
    private double? BoilingPressure(double temperature) =>
        temperature > _data.VapourPressureStart ? _vapourPressure?.Invoke(temperature) : null;
}
