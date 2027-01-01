namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// Makes the borders of regions whose primary coordinate is the pressure: isotherms and the saturation curve, expressed
/// as temperature, enthalpy or entropy.
/// </summary>
internal sealed class PressureBorders(SurfaceSource source, SurfaceKind kind)
{
    /// <summary>The steps in K in which a temperature is raised until the model accepts it.</summary>
    private const double TemperatureStep = 0.5;
    private const int MaximumSteps = 1000;

    private readonly Property _property = kind.Secondary;

    private bool IsTemperature => _property == Property.Temperature;

    /// <summary>The curve of constant temperature.</summary>
    /// <param name="range">The pressures it is needed for.</param>
    /// <param name="temperature">In K.</param>
    public BorderCurve Isotherm(AxisScale range, double temperature) => IsTemperature
        ? _ => temperature
        : SplineThrough(range, pressure => At(pressure, temperature)[_property]);

    /// <summary>
    /// The coldest liquid. A fluid may be solid at the lowest temperature, depending on the pressure. The temperature
    /// is then raised until it is not.
    /// </summary>
    /// <remarks>
    /// At the pressure of the triple point the next higher temperature would belong to the vapour, so the border then
    /// is the boiling liquid. The original takes the vapour. Its curve then swings far out of the liquid at the lowest
    /// pressures and spoils the tables: see 05-S-2 in docs/DIFFERENCES.md.
    /// </remarks>
    /// <param name="range">The pressures it is needed for.</param>
    /// <param name="temperature">The lowest temperature in K.</param>
    public BorderCurve Coldest(AxisScale range, double temperature)
    {
        BorderCurve boiling = SaturatedLiquid(range);
        return SplineThrough(
            range,
            pressure => ColdestAt(pressure, temperature) is { Phase: not Phase.Gas } liquid
                ? liquid[_property]
                : boiling(pressure));
    }

    /// <summary>The curve of a temperature that depends on the pressure.</summary>
    /// <param name="range">The pressures it is needed for.</param>
    /// <param name="temperatureAt">Returns the temperature in K for a pressure in Pa.</param>
    public BorderCurve Along(AxisScale range, Func<double, double> temperatureAt) =>
        SplineThrough(range, pressure => At(pressure, temperatureAt(pressure))[_property]);

    /// <summary>The boiling liquid.</summary>
    /// <remarks>
    /// The original replaces the saturation curve by a coarse spline in some cases. That can be wrong by 0.2 K, and
    /// then the liquid is taken for the vapour: see 05-S-1 in docs/DIFFERENCES.md.
    /// </remarks>
    /// <param name="range">The pressures it is needed for.</param>
    public BorderCurve SaturatedLiquid(AxisScale range) => Saturated(range, pair => pair.Liquid);

    /// <summary>The saturated vapour.</summary>
    /// <inheritdoc cref="SaturatedLiquid"/>
    public BorderCurve SaturatedVapour(AxisScale range) => Saturated(range, pair => pair.Vapour);

    private BorderCurve Saturated(AxisScale range, Func<SaturatedPair, SaturatedPhase> phase)
    {
        // Where a curve ends below the critical pressure, its end is used for the short rest.
        SaturatedPair PairAt(double pressure) =>
            source.Saturation.AtPressure(Math.Min(pressure, source.HighestBoilingPressure))
            ?? throw new SolutionNotFoundException(
                $"The tables of {source.Model.Name} need the saturated state at {pressure} Pa, which cannot be "
                + $"calculated.");

        double Exact(double pressure) => phase(PairAt(pressure))[_property];

        // The temperature never jumps.
        return IsTemperature || source.IsSaturationSmoothOn(range, source.CriticalPressure)
            ? Exact
            : SplineThrough(range, Exact);
    }

    private FluidState At(double pressure, double temperature) =>
        source.Model.StateAt(Property.Pressure, pressure, Property.Temperature, temperature);

    private FluidState ColdestAt(double pressure, double temperature)
    {
        for (int step = 0; ; step++)
        {
            try
            {
                return At(pressure, temperature + step * TemperatureStep);
            }
            catch (FluidPropertyException) when (step < MaximumSteps)
            {
                // The fluid is solid here. A little warmer it may not be.
            }
        }
    }

    private static BorderCurve SplineThrough(AxisScale range, Func<double, double> function) =>
        BorderSpline.Through(AxisScale.Logarithmic(range.Lower, range.Upper), function);
}
