namespace CoolPropSharp.Tables.Grids;

/// <summary>Where a state should lie along a line of a grid, as far as its neighbours tell.</summary>
/// <param name="Place">The place in steps of the grid.</param>
/// <param name="Error">How far the state may be from it, in steps as well.</param>
internal readonly record struct ExpectedPlace(double Place, double Error);
