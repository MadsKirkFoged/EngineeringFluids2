using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

/// <summary>Tests the one-line functions with a fake gas, for which every expected value follows by hand.</summary>
[TestClass]
public class CoolPropTests
{
    private readonly FakeGas _gas = new();

    [TestMethod]
    public void PropsSI_returns_a_property_whatever_the_order_of_the_inputs()
    {
        // rho = p M / (R T) = 1e5 * 0.02 / (8 * 250) = 1
        Assert.AreEqual(1, CoolProp.PropsSI("D", "T", 250, "P", 1e5, _gas), 1e-15);
        Assert.AreEqual(1, CoolProp.PropsSI("D", "P", 1e5, "T", 250, _gas), 1e-15);
    }

    [TestMethod]
    public void PropsSI_returns_derivatives()
    {
        // At 250 K and 1e5 Pa: rho = 50 mol/m3, so (dp/dT) at constant rho = rho R = 400 Pa/K.
        Assert.AreEqual(400, CoolProp.PropsSI("d(P)/d(T)|Dmolar", "T", 250, "P", 1e5, _gas), 1e-12);
        Assert.AreEqual(8, CoolProp.PropsSI("d(d(P)/d(T)|Dmolar)/d(Dmolar)|T", "T", 250, "P", 1e5, _gas));
        Assert.AreEqual(7, CoolProp.PropsSI("d(P)/d(T)|sigma", "T", 250, "Q", 0, _gas));
    }

    [TestMethod]
    [DataRow("", "", DisplayName = "no input names")]
    [DataRow("Foo", "Bar", DisplayName = "meaningless input names")]
    [DataRow("T", "P", DisplayName = "impossible input values")]
    public void PropsSI_returns_a_constant_without_looking_at_the_inputs(string name1, string name2)
    {
        Assert.AreEqual(500, CoolProp.PropsSI("Tcrit", name1, -1, name2, -1, _gas));
        Assert.AreEqual(0, _gas.StateCount);
    }

    [TestMethod]
    public void PropsSI_returns_an_input_itself_without_checking_it()
    {
        Assert.AreEqual(-300, CoolProp.PropsSI("T", "T", -300, "P", 1e5, _gas));
        Assert.AreEqual(1e5, CoolProp.PropsSI("P", "T", -300, "P", 1e5, _gas));
        Assert.AreEqual(0, _gas.StateCount);
    }

    [TestMethod]
    public void The_quality_of_a_single_phase_is_minus_one()
    {
        Assert.AreEqual(-1, CoolProp.PropsSI("Q", "T", 300, "P", 1e5, _gas));
    }

    [TestMethod]
    public void PropsSI_explains_what_is_wrong()
    {
        Assert.ThrowsException<OutOfRangeException>(() => CoolProp.PropsSI("D", "T", -1, "P", 1e5, _gas));
        Assert.ThrowsException<PropertyNotAvailableException>(() => CoolProp.PropsSI("V", "T", 300, "P", 1e5, _gas));
        Assert.ThrowsException<UnsupportedInputException>(() => CoolProp.PropsSI("D", "T", 300, "T", 300, _gas));

        var badInput = Assert.ThrowsException<UnknownPropertyException>(
            () => CoolProp.PropsSI("D", "t", 300, "P", 1e5, _gas));
        StringAssert.Contains(badInput.Message, "'t'");

        var badOutput = Assert.ThrowsException<UnknownPropertyException>(
            () => CoolProp.PropsSI("density", "T", 300, "P", 1e5, _gas));
        StringAssert.Contains(badOutput.Message, "'density'");
    }

    [TestMethod]
    public void TryPropsSI_reports_success_and_failure()
    {
        Assert.IsTrue(CoolProp.TryPropsSI("D", "T", 250, "P", 1e5, _gas, out double density));
        Assert.AreEqual(1, density, 1e-15);

        Assert.IsFalse(CoolProp.TryPropsSI("D", "T", -1, "P", 1e5, _gas, out double nothing));
        Assert.AreEqual(0, nothing);
        Assert.IsFalse(CoolProp.TryPropsSI("D", "T", 300, "P", 1e5, "Methane[2]", out _));
    }

    [TestMethod]
    public void PhaseSI_returns_the_name_of_the_phase()
    {
        Assert.AreEqual("gas", CoolProp.PhaseSI("T", 300, "P", 1e5, _gas));
        Assert.AreEqual("twophase", CoolProp.PhaseSI("T", 300, "Q", 0.5, _gas));
    }

    [TestMethod]
    public void Props1SI_returns_constants_only()
    {
        Assert.AreEqual(500, CoolProp.Props1SI(_gas, "Tcrit"));
        Assert.ThrowsException<UnsupportedInputException>(() => CoolProp.Props1SI(_gas, "T"));
        Assert.ThrowsException<PropertyNotAvailableException>(() => CoolProp.Props1SI(_gas, "pcrit"));
    }

    [TestMethod]
    [DataRow("Foo::Water", "Tcrit")]
    [DataRow("Tcrit", "Foo::Water")]
    public void Props1SI_finds_the_fluid_in_either_argument(string one, string other)
    {
        var error = Assert.ThrowsException<UnknownFluidException>(() => CoolProp.Props1SI(one, other));

        StringAssert.Contains(error.Message, "'Foo'");
    }

    [TestMethod]
    [DataRow("BICUBIC&HEOS::Water")]
    [DataRow("TTSE&HEOS::Water")]
    [DataRow("SVDSBTL&HEOS::Water")]
    public void One_line_calls_refuse_backends_that_must_calculate_tables_first(string fluid)
    {
        var error = Assert.ThrowsException<UnsupportedModelException>(
            () => CoolProp.PropsSI("D", "T", 300, "P", 1e5, fluid));

        StringAssert.Contains(error.Message, "LoadModel");
        Assert.IsTrue(CoolProp.IsValidFluid(fluid));
        Assert.AreEqual("7732-18-5", CoolProp.DescribeFluid(fluid).CasNumber);
    }

    [TestMethod]
    public void A_malformed_fluid_string_is_not_a_valid_fluid()
    {
        Assert.IsFalse(CoolProp.IsValidFluid("Methane[2]"));
        Assert.IsFalse(CoolProp.IsValidFluid("REFPROP::Water"));
    }

    [TestMethod]
    public void A_model_without_description_says_so()
    {
        Assert.ThrowsException<PropertyNotAvailableException>(() => _gas.Description);
    }
}
