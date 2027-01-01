namespace CoolPropSharp.Tables.Grids;

/// <summary>A point of a grid, or the cell of which it is the corner with the lowest values.</summary>
internal readonly record struct GridPosition(int Column, int Row)
{
    public GridPosition Moved(int columns, int rows) => new(Column + columns, Row + rows);
}
