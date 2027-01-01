using CoolPropSharp.Tables.Grids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Grids;

[TestClass]
public sealed class GridTableOptionsTests
{
    [TestMethod]
    public void The_usual_grid_has_200_points_in_each_direction()
    {
        Assert.AreEqual(200, GridTableOptions.Default.ColumnCount);
        Assert.AreEqual(200, GridTableOptions.Default.RowCount);
    }

    [TestMethod]
    public void The_options_of_a_fluid_string_replace_the_usual_grid()
    {
        var usual = new GridTableOptions { ColumnCount = 30, RowCount = 40 };

        GridTableOptions changed = GridTableOptionsReader.Read(
            """{"grid": {"Nx": 60, "Ny": 50}, "schema": 1}""", usual);

        Assert.AreEqual(new GridTableOptions { ColumnCount = 60, RowCount = 50 }, changed);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("{}")]
    [DataRow("""{"schema": 1}""")]
    public void Without_a_grid_in_the_fluid_string_the_usual_one_is_used(string? json)
    {
        var usual = new GridTableOptions { ColumnCount = 30, RowCount = 40 };

        Assert.AreEqual(usual, GridTableOptionsReader.Read(json, usual));
    }

    [TestMethod]
    [DataRow("""{"grid": {"Nx": 60}}""", "needs both")]
    [DataRow("""{"grid": {"Nx": 60, "Ny": 50, "Nz": 40}}""", "no option \"Nz\"")]
    [DataRow("""{"grid": {"Nx": 60.5, "Ny": 50}}""", "\"Nx\" is 60.5")]
    [DataRow("""{"grid": {"Nx": "60", "Ny": 50}}""", "must be a number")]
    [DataRow("""{"grid": 60}""", "grid must be a JSON object")]
    [DataRow("""{"schema": 2}""", "must be 1")]
    [DataRow("""{"rank": 20}""", "no option \"rank\"")]
    [DataRow("[1, 2]", "must be a JSON object")]
    [DataRow("grid", "'grid'")]
    [DataRow("""{"\ud800": 1}""", "surrogate", DisplayName = "half of a surrogate pair")]
    [DataRow("""{"grid": {"Nx": 1, "Ny": 50}}""", "2 to")]
    [DataRow("""{"grid": {"Nx": 2000, "Ny": 2000}}""", "at most")]
    public void A_mistake_in_the_options_is_explained(string json, string expected)
    {
        var error = Assert.ThrowsException<InvalidTableOptionsException>(
            () => GridTableOptionsReader.Read(json, GridTableOptions.Default));

        StringAssert.Contains(error.Message, expected);
    }

    [TestMethod]
    public void A_model_refuses_an_impossible_grid_at_once()
    {
        var options = new GridTableOptions { ColumnCount = 0 };

        Assert.ThrowsException<InvalidTableOptionsException>(
            () => GridTableModel.Create(Fluid.LoadPure("Water"), TableInterpolation.Bicubic, options));
    }
}
