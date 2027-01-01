namespace CoolPropSharp;

/// <summary>How a <see cref="GridTableModel"/> calculates a value between the points of its tables.</summary>
public enum TableInterpolation
{
    /// <summary>
    /// A polynomial of third degree in both directions within each cell of the grid. More accurate, and without jumps from one
    /// cell to the next. (BICUBIC)
    /// </summary>
    Bicubic,

    /// <summary>
    /// A Taylor series of second degree around the nearest point of the grid. (TTSE, tabular Taylor series extrapolation)
    /// </summary>
    TaylorSeries,
}
