namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// Maps a range of pressure or temperature to the range from 0 to 1. Nodes are evenly spaced there, so the choice of
/// the mapping decides where a table has many nodes.
/// </summary>
internal sealed class AxisScale
{
    private readonly Func<double, double> _toUnit;
    private readonly Func<double, double> _fromUnit;

    private AxisScale(double lower, double upper, Func<double, double> toUnit, Func<double, double> fromUnit)
    {
        if (!(lower < upper))
        {
            throw new ArgumentException(InvariantText.Of($"A region cannot extend from {lower} to {upper}."));
        }

        Lower = lower;
        Upper = upper;
        _toUnit = toUnit;
        _fromUnit = fromUnit;
    }

    public double Lower { get; }

    public double Upper { get; }

    public bool Contains(double value) => value >= Lower && value <= Upper;

    /// <summary>Returns the position from 0 to 1 of a value.</summary>
    public double ToUnit(double value) => _toUnit(value);

    /// <summary>Returns the value at a position from 0 to 1.</summary>
    public double FromUnit(double position) => _fromUnit(position);

    /// <summary>All parts of the range count the same.</summary>
    public static AxisScale Linear(double lower, double upper)
    {
        double inverseWidth = 1 / (upper - lower);
        return new AxisScale(
            lower, upper, value => (value - lower) * inverseWidth, position => lower + position * (upper - lower));
    }

    /// <summary>Each decade counts the same.</summary>
    public static AxisScale Logarithmic(double lower, double upper)
    {
        AxisScale logarithm = Linear(Math.Log(lower), Math.Log(upper));
        return new AxisScale(
            lower,
            upper,
            value => logarithm.ToUnit(Math.Log(value)),
            position => Math.Exp(logarithm.FromUnit(position)));
    }

    /// <summary>For a range that ends at the critical point, next to which the nodes crowd.</summary>
    /// <remarks>
    /// The densities of liquid and vapour approach each other with the exponent 0.326 of the distance to the critical
    /// point. As a function of the cube root of the distance they are nearly straight lines.
    /// </remarks>
    public static AxisScale DenseAtUpperEnd(double lower, double upper) => new(
        lower,
        upper,
        value => 1 - Math.Cbrt((upper - value) / (upper - lower)),
        position => upper - (upper - lower) * Cube(1 - position));

    /// <summary>For a range that starts at the critical point.</summary>
    /// <inheritdoc cref="DenseAtUpperEnd" path="/remarks"/>
    public static AxisScale DenseAtLowerEnd(double lower, double upper) => new(
        lower,
        upper,
        value => Math.Cbrt((value - lower) / (upper - lower)),
        position => lower + (upper - lower) * Cube(position));

    private static double Cube(double x) => x * x * x;
}
