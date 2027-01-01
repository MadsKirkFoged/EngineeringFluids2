namespace CoolPropSharp.Tables.Surfaces;

/// <summary>A border of a region: the secondary coordinate as a function of the primary one.</summary>
/// <param name="primary">Pressure in Pa or temperature in K.</param>
internal delegate double BorderCurve(double primary);

/// <summary>
/// A part of the range of a fluid in which all properties are smooth, for example the liquid. It lies between two
/// curves, and each of its points has two coordinates from 0 to 1.
/// </summary>
/// <remarks>
/// A border can follow the saturation curve exactly. No cell of a table then contains a jump between liquid and vapour.
/// </remarks>
internal sealed class Region
{
    private readonly BorderCurve _lower;
    private readonly BorderCurve _upper;
    private readonly bool _isLogarithmic;

    /// <param name="name">For messages, for example "liquid".</param>
    /// <param name="primary">The range of the primary coordinate.</param>
    /// <param name="lower">The lower border.</param>
    /// <param name="upper">The upper border.</param>
    /// <param name="excluded">The phase on the other side of the saturation curve, if this curve is a border.</param>
    /// <param name="isLogarithmic">
    /// Whether the logarithm of the secondary coordinate is mapped. A density needs it.
    /// </param>
    public Region(
        string name,
        AxisScale primary,
        BorderCurve lower,
        BorderCurve upper,
        Phase? excluded = null,
        bool isLogarithmic = false)
    {
        Name = name;
        Primary = primary;
        _lower = lower;
        _upper = upper;
        Excluded = excluded;
        _isLogarithmic = isLogarithmic;
    }

    public string Name { get; }

    public AxisScale Primary { get; }

    /// <summary>
    /// A phase that does not belong into the region. At the lowest pressure a region has no width, and rounding errors
    /// decide on which side of the saturation curve a node lies.
    /// </summary>
    public Phase? Excluded { get; }

    /// <summary>Returns the lower and the upper border at a value of the primary coordinate.</summary>
    public (double Lower, double Upper) BordersAt(double primary) => (_lower(primary), _upper(primary));

    /// <summary>Returns the coordinates of a point from 0 to 1, or null when it is outside of the region.</summary>
    public UnitPoint? Locate(double primary, double secondary)
    {
        if (!Primary.Contains(primary))
        {
            return null;
        }

        (double lower, double upper) = BordersAt(primary);
        bool isInside = secondary >= lower && secondary <= upper && lower < upper;
        return isInside
            ? new UnitPoint(
                Along: Primary.ToUnit(primary),
                Across: (Scaled(secondary) - Scaled(lower)) / (Scaled(upper) - Scaled(lower)))
            : null;
    }

    /// <summary>Returns the primary and the secondary coordinate of a point.</summary>
    public (double Primary, double Secondary) At(UnitPoint point)
    {
        double primary = Primary.FromUnit(point.Along);
        (double lower, double upper) = BordersAt(primary);
        double scaled = Scaled(lower) + point.Across * (Scaled(upper) - Scaled(lower));
        return (primary, _isLogarithmic ? Math.Exp(scaled) : scaled);
    }

    private double Scaled(double secondary) => _isLogarithmic ? Math.Log(secondary) : secondary;
}

/// <summary>A point in a region.</summary>
/// <param name="Along">Position in the direction of the primary coordinate, from 0 to 1.</param>
/// <param name="Across">Position between the lower border, 0, and the upper border, 1.</param>
internal readonly record struct UnitPoint(double Along, double Across);
