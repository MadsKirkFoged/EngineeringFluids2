namespace CoolPropSharp.Tables.Grids;

/// <summary>A place in a table together with the position whose formula is used for it.</summary>
/// <param name="X">Enthalpy or temperature.</param>
/// <param name="Y">Pressure in Pa.</param>
/// <param name="Position">The cell or point of the grid.</param>
internal readonly record struct GridPoint(double X, double Y, GridPosition Position);
