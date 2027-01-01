namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// The box around the critical point in which states come from a model and not from tables.
/// </summary>
/// <remarks>
/// The box is a rectangle in pressure and temperature. In pressure and enthalpy or entropy it is the smallest rectangle
/// around that one. There is no box in temperature and density.
/// </remarks>
internal sealed class CriticalPatch
{
    /// <summary>
    /// Number of steps in which each side of the box is followed to find its enthalpies and entropies.
    /// </summary>
    private const int StepsPerSide = 24;

    private readonly SurfaceSource _source;
    private readonly ValueRange _pressures;
    private readonly ValueRange _temperatures;
    private readonly ValueRange _enthalpies;
    private readonly ValueRange _entropies;

    /// <param name="source">The model for the states in the box.</param>
    /// <param name="box">Its size, relative to the critical point of this model.</param>
    public CriticalPatch(SurfaceSource source, CriticalPatchBox box)
    {
        _source = source;
        Box = box;
        _pressures = new ValueRange(
            box.LowestPressure * source.CriticalPressure, box.HighestPressure * source.CriticalPressure);
        _temperatures = new ValueRange(
            box.LowestTemperature * source.CriticalTemperature, box.HighestTemperature * source.CriticalTemperature);

        FluidState[] states = [.. StatesOnBorder()];
        _enthalpies = ValueRange.Around(states.Select(state => state[Property.MassEnthalpy]));
        _entropies = ValueRange.Around(states.Select(state => state[Property.MassEntropy]));
    }

    /// <summary>The size of the box, relative to the critical point.</summary>
    public CriticalPatchBox Box { get; }

    /// <summary>Whether a point lies in the box.</summary>
    public bool Contains(SurfaceKind kind, double primary, double secondary) =>
        kind != SurfaceKind.TemperatureDensity && _pressures.Contains(primary) && RangeOf(kind).Contains(secondary);

    /// <summary>Calculates a state in the box.</summary>
    /// <inheritdoc cref="FluidModel.StateAt" path="/exception"/>
    public FluidState StateAt(SurfaceKind kind, double primary, double secondary) =>
        _source.StateAt(kind, primary, secondary);

    private ValueRange RangeOf(SurfaceKind kind) => kind.Secondary switch
    {
        Property.Temperature => _temperatures,
        Property.MassEnthalpy => _enthalpies,
        _ => _entropies,
    };

    private IEnumerable<FluidState> StatesOnBorder()
    {
        for (int i = 0; i <= StepsPerSide; i++)
        {
            double fraction = (double)i / StepsPerSide;
            double temperature = _temperatures.At(fraction);
            double pressure = _pressures.At(fraction);
            (double Temperature, double Pressure)[] points =
            [
                (temperature, _pressures.Lowest),
                (temperature, _pressures.Highest),
                (_temperatures.Lowest, pressure),
                (_temperatures.Highest, pressure),
            ];
            foreach ((double t, double p) in points)
            {
                if (TryStateAt(t, p) is { } state)
                {
                    yield return state;
                }
            }
        }
    }

    /// <summary>The model may refuse a point that is just saturated or too hot. The others are enough.</summary>
    private FluidState? TryStateAt(double temperature, double pressure)
    {
        try
        {
            return _source.StateAt(SurfaceKind.PressureTemperature, pressure, temperature);
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }

    /// <summary>A range of values, including both limits.</summary>
    private readonly record struct ValueRange(double Lowest, double Highest)
    {
        /// <summary>Returns the smallest range with all values. It contains nothing when there are no values.</summary>
        public static ValueRange Around(IEnumerable<double> values)
        {
            double[] all = [.. values];
            return new ValueRange(
                all.DefaultIfEmpty(double.PositiveInfinity).Min(), all.DefaultIfEmpty(double.NegativeInfinity).Max());
        }

        public bool Contains(double value) => value >= Lowest && value <= Highest;

        public double At(double fraction) => Lowest + fraction * (Highest - Lowest);
    }
}
