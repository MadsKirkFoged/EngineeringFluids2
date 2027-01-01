using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Grids;

/// <summary>The properties of the saturated liquid, or of the saturated vapour, at many pressures.</summary>
internal sealed class SaturatedPhaseTable
{
    private readonly Dictionary<Property, double[]> _values;
    private readonly Dictionary<Property, double[]> _logarithms;

    /// <param name="pressures">Each pressure in Pa.</param>
    /// <param name="values">
    /// One number per pressure for each of the <see cref="StoredProperties"/>. NaN stands for one that is not known.
    /// </param>
    public SaturatedPhaseTable(double[] pressures, IReadOnlyDictionary<Property, double[]> values)
    {
        LogPressures = Array.ConvertAll(pressures, Math.Log);
        _values = new Dictionary<Property, double[]>(values)
        {
            [Property.Pressure] = pressures,
        };
        _logarithms = s_logarithmic.ToDictionary(property => property, property => Array.ConvertAll(values[property], Math.Log));
    }

    /// <summary>Density and viscosity of the vapour change by powers of ten, so their logarithms are interpolated.</summary>
    private static readonly Property[] s_logarithmic = [Property.MolarDensity, Property.Viscosity];

    /// <summary>The properties that are known at each point.</summary>
    public static IReadOnlyList<Property> StoredProperties { get; } =
    [
        Property.Temperature,
        Property.MolarDensity,
        Property.MolarEnthalpy,
        Property.MolarEntropy,
        Property.MolarInternalEnergy,
        Property.MolarIsobaricHeatCapacity,
        Property.MolarIsochoricHeatCapacity,
        Property.SpeedOfSound,
        Property.Viscosity,
        Property.ThermalConductivity,
    ];

    public double[] LogPressures { get; }

    public double[] Temperatures => _values[Property.Temperature];

    /// <summary>The numbers of a stored property.</summary>
    public double[] this[Property property] => _values[property];

    /// <summary>Returns a stored property. It is NaN where it is not known.</summary>
    public double At(double pressure, Property property)
    {
        double logPressure = Math.Log(pressure);
        int first = FourPointInterpolation.FirstPointFor(LogPressures, logPressure);
        return _logarithms.TryGetValue(property, out double[]? logarithms)
            ? Math.Exp(FourPointInterpolation.Value(LogPressures, logarithms, first, logPressure))
            : FourPointInterpolation.Value(LogPressures, _values[property], first, logPressure);
    }

    /// <summary>Returns the pressure in Pa at which the phase is saturated.</summary>
    public double PressureAt(double temperature)
    {
        int first = FourPointInterpolation.FirstPointFor(Temperatures, temperature);
        return Math.Exp(FourPointInterpolation.Value(Temperatures, LogPressures, first, temperature));
    }

    /// <summary>
    /// Returns a stored property at a temperature or pressure, interpolated without a logarithm, together with the lowest and
    /// highest of its values at the two points around it.
    /// </summary>
    public (double Value, double Minimum, double Maximum) Bracket(Property known, double at, Property property)
    {
        double[] x = known == Property.Pressure ? LogPressures : Temperatures;
        double[] y = _values[property];
        double place = known == Property.Pressure ? Math.Log(at) : at;
        int lower = SortedValues.IntervalOf(x, place);

        double value = FourPointInterpolation.Value(x, y, FourPointInterpolation.FirstPointFor(x, place), place);
        return (value, Math.Min(y[lower], y[lower + 1]), Math.Max(y[lower], y[lower + 1]));
    }

    /// <summary>
    /// Returns the derivative of a stored property or the pressure along the saturation curve.
    /// </summary>
    /// <param name="of">The property.</param>
    /// <param name="withRespectTo">Temperature or pressure.</param>
    /// <param name="at">The temperature or pressure.</param>
    public double Slope(Property of, Property withRespectTo, double at)
    {
        double[] x = _values[withRespectTo];
        return FourPointInterpolation.Slope(x, _values[of], FourPointInterpolation.FirstPointFor(x, at), at);
    }
}
