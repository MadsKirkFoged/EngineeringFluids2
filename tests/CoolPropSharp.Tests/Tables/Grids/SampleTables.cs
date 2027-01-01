namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>Tables that several tests use. Each is calculated once, when the first test needs it.</summary>
internal static class SampleTables
{
    private static readonly GridTableOptions s_smallGrid = new() { ColumnCount = 100, RowCount = 100 };

    private static readonly Lazy<GridTableModel> s_water = new(() => Create("Water", s_smallGrid));
    private static readonly Lazy<GridTableModel> s_propane = new(() => Create("n-Propane", s_smallGrid));
    private static readonly Lazy<GridTableModel> s_refrigerant = new(() => Create("R410A", s_smallGrid));
    private static readonly Lazy<GridTableModel> s_usualWater = new(() => Create("Water", GridTableOptions.Default));

    /// <summary>Water with 100 columns and rows.</summary>
    public static GridTableModel Water(TableInterpolation method) => s_water.Value.With(method);

    /// <summary>Propane with 100 columns and rows.</summary>
    public static GridTableModel Propane(TableInterpolation method) => s_propane.Value.With(method);

    /// <summary>A blend, whose bubble and dew points differ, with 100 columns and rows.</summary>
    public static GridTableModel Refrigerant(TableInterpolation method) => s_refrigerant.Value.With(method);

    /// <summary>Water with the usual grid of the original.</summary>
    public static GridTableModel UsualWater(TableInterpolation method) => s_usualWater.Value.With(method);

    /// <summary>New tables for a single test.</summary>
    public static GridTableModel Create(string fluid, int columns, int rows) =>
        Create(fluid, new GridTableOptions { ColumnCount = columns, RowCount = rows });

    private static GridTableModel Create(string fluid, GridTableOptions options) =>
        GridTableModel.Create(Fluid.Load(fluid), TableInterpolation.Bicubic, options);
}
