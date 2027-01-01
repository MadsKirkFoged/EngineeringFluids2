namespace CoolPropSharp;

/// <summary>The size of the tables of a <see cref="GridTableModel"/>. The defaults are those of CoolProp 8.1.0.</summary>
/// <remarks>
/// In a fluid string the same options are written as JSON:
/// <c>BICUBIC&amp;HEOS::Water?{"grid": {"Nx": 100, "Ny": 50}}</c>.
/// </remarks>
public sealed record GridTableOptions
{
    /// <summary>The usual number of points in each direction.</summary>
    public const int DefaultCount = 200;

    private const int MinimumCount = 2;
    private const int MaximumCount = 100_000;
    private const int MaximumProduct = 1_000_000;

    /// <summary>The usual settings.</summary>
    public static GridTableOptions Default { get; } = new();

    /// <summary>
    /// Number of enthalpies and temperatures in the tables. The error of an interpolated value is about proportional to its
    /// fourth power for <see cref="TableInterpolation.Bicubic"/>, and to its third for the other method. (TABULAR_NX, grid.Nx)
    /// </summary>
    public int ColumnCount { get; init; } = DefaultCount;

    /// <summary>Number of pressures in the tables. (TABULAR_NY, grid.Ny)</summary>
    public int RowCount { get; init; } = DefaultCount;

    /// <exception cref="InvalidTableOptionsException">The grid is too small or too large.</exception>
    internal void Validate()
    {
        if (ColumnCount is < MinimumCount or > MaximumCount || RowCount is < MinimumCount or > MaximumCount)
        {
            throw new InvalidTableOptionsException(
                $"A grid has {MinimumCount} to {MaximumCount} points in each direction, not {ColumnCount} and {RowCount}.");
        }

        if ((long)ColumnCount * RowCount > MaximumProduct)
        {
            throw new InvalidTableOptionsException($"A grid has at most {MaximumProduct} points, but {ColumnCount} x {RowCount} are more.");
        }
    }

}
