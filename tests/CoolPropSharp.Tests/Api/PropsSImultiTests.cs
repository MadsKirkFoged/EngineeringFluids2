using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

[TestClass]
public class PropsSImultiTests
{
    private static readonly double[] s_none = [];

    private readonly FakeGas _gas = new();

    [TestMethod]
    public void Rows_are_states_and_columns_are_outputs()
    {
        double?[,] table = CoolProp.PropsSImulti(["Dmolar", "T", "M"], "T", [250, 500], "P", [1e5, 1e5], _gas);

        AssertTable(new double?[,] { { 50, 250, 0.02 }, { 25, 500, 0.02 } }, table);
        Assert.AreEqual(2, _gas.StateCount);
    }

    [TestMethod]
    public void A_state_that_does_not_exist_leaves_its_row_empty()
    {
        double?[,] table = CoolProp.PropsSImulti(["Dmolar", "M"], "T", [250, -5, 500], "P", [1e5, 1e5, 1e5], _gas);

        AssertTable(new double?[,] { { 50, 0.02 }, { null, null }, { 25, 0.02 } }, table);
    }

    [TestMethod]
    public void An_output_that_is_not_available_leaves_its_cell_empty()
    {
        double?[,] table = CoolProp.PropsSImulti(["Dmolar", "viscosity"], "T", [250], "P", [1e5], _gas);

        AssertTable(new double?[,] { { 50, null } }, table);
    }

    [TestMethod]
    public void The_first_failure_is_reported_when_there_is_no_result_at_all()
    {
        var error = Assert.ThrowsException<OutOfRangeException>(
            () => CoolProp.PropsSImulti(["Dmolar"], "T", [-5, -6], "P", [1e5, 1e5], _gas));

        StringAssert.Contains(error.Message, "-5");
    }

    [TestMethod]
    public void Constants_need_no_inputs()
    {
        double?[,] table = CoolProp.PropsSImulti(["Tcrit", "M"], "", s_none, "", s_none, _gas);

        AssertTable(new double?[,] { { 500, 0.02 } }, table);
    }

    [TestMethod]
    public void Without_states_the_table_has_no_rows()
    {
        double?[,] table = CoolProp.PropsSImulti(["D", "H"], "T", s_none, "P", s_none, _gas);

        Assert.AreEqual(0, table.GetLength(0));
        Assert.AreEqual(2, table.GetLength(1));
    }

    [TestMethod]
    public void A_wrong_use_is_an_argument_error()
    {
        Assert.ThrowsException<ArgumentException>(
            () => CoolProp.PropsSImulti([], "T", [300], "P", [1e5], _gas));
        Assert.ThrowsException<ArgumentException>(
            () => CoolProp.PropsSImulti(["D"], "T", [300, 310], "P", [1e5], _gas));
    }

    private static void AssertTable(double?[,] expected, double?[,] actual)
    {
        Assert.AreEqual(expected.GetLength(0), actual.GetLength(0), "Number of rows");
        Assert.AreEqual(expected.GetLength(1), actual.GetLength(1), "Number of columns");
        CollectionAssert.AreEqual(expected.Cast<double?>().ToArray(), actual.Cast<double?>().ToArray());
    }
}
