using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Grids;

/// <summary>The values along one side of a grid. They have the same distance, or the same ratio on a logarithmic axis.</summary>
/// <remarks>
/// A place on the axis is counted in steps: 2.5 is in the middle between the third and the fourth value.
/// </remarks>
internal sealed class GridAxis
{
    private readonly double[] _values;
    private readonly bool _isLogarithmic;

    private GridAxis(double[] values, bool isLogarithmic)
    {
        _values = values;
        _isLogarithmic = isLogarithmic;
        Step = (Scaled(Maximum) - Scaled(Minimum)) / (Count - 1);
    }

    public int Count => _values.Length;

    public double Minimum => _values[0];

    public double Maximum => _values[^1];

    /// <summary>Distance of two neighbours, or of their logarithms.</summary>
    private double Step { get; }

    public double this[int index] => _values[index];

    public static GridAxis Linear(double minimum, double maximum, int count) => new(
        [.. Enumerable.Range(0, count).Select(i => minimum + (maximum - minimum) / (count - 1) * i)],
        isLogarithmic: false);

    /// <remarks>
    /// The first value is not rounded, because the saturation curve starts at the same pressure. If one of them were lower by a
    /// rounding error, a gas in between would be beside the curve for one and not for the other.
    /// </remarks>
    public static GridAxis Logarithmic(double minimum, double maximum, int count) => new(
        [
            minimum,
            .. Enumerable.Range(1, count - 1)
                .Select(i => Math.Exp(Math.Log(minimum) + Math.Log(maximum / minimum) / (count - 1) * i)),
        ],
        isLogarithmic: true);

    /// <summary>Whether the axis covers a value. It may be outside by a rounding error.</summary>
    public bool Contains(double value)
    {
        const double RoundingError = 1e-9;
        return PlaceOf(value) >= -RoundingError && PlaceOf(value) <= Count - 1 + RoundingError;
    }

    /// <summary>Where a value lies, counted in steps from the first one. Minus infinity if it has no logarithm.</summary>
    public double PlaceOf(double value) => _isLogarithmic && value <= 0
        ? double.NegativeInfinity
        : (Scaled(value) - Scaled(Minimum)) / Step;

    /// <summary>Returns the value at a place. This is the inverse of <see cref="PlaceOf"/>, also beyond the ends.</summary>
    public double ValueAt(double place)
    {
        double scaled = Scaled(Minimum) + place * Step;
        return _isLogarithmic ? Math.Exp(scaled) : scaled;
    }

    /// <summary>Index of the interval that contains a value. Beyond the ends it is the first or last one.</summary>
    public int IntervalOf(double value) => SortedValues.IntervalOf(_values, value);

    /// <summary>Index of the nearest value on the scale of the axis.</summary>
    public int NearestTo(double value)
    {
        int lower = IntervalOf(value);
        double middle = _isLogarithmic
            ? Math.Sqrt(_values[lower] * _values[lower + 1])
            : (_values[lower] + _values[lower + 1]) / 2;
        return value > middle ? lower + 1 : lower;
    }

    private double Scaled(double value) => _isLogarithmic ? Math.Log(value) : value;
}
