namespace CoolPropSharp.Tables.Grids;

/// <summary>A property at one point of a grid, with its derivatives with respect to the two variables of the table.</summary>
internal readonly record struct NodeValues(double Value, double X, double Y, double XX, double XY, double YY)
{
    /// <summary>What stands at a point where the fluid has no single phase or the equation of state fails.</summary>
    public static NodeValues Hole { get; } =
        new(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);

    public bool IsFinite => double.IsFinite(Value + X + Y + XX + XY + YY);
}
