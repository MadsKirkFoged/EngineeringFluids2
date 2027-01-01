using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>The text interface of humid air.</summary>
[TestClass]
public class HAPropsSITests
{
    [TestMethod]
    [DataRow("T Tdb T_db")]
    [DataRow("B Twb T_wb WetBulb")]
    [DataRow("D Tdp T_dp DewPoint")]
    [DataRow("W Omega HumRat")]
    [DataRow("psi_w Y")]
    [DataRow("R RH RelHum")]
    [DataRow("V Vda")]
    [DataRow("H Hda Enthalpy")]
    [DataRow("U Uda InternalEnergy")]
    [DataRow("S Sda Entropy")]
    [DataRow("C cp")]
    [DataRow("Cha cp_ha")]
    [DataRow("CVha cv_ha")]
    [DataRow("M Visc mu")]
    [DataRow("K k Conductivity")]
    public void All_names_of_a_property_mean_the_same(string names)
    {
        double[] values = [.. names.Split(' ').Select(name =>
            CoolProp.HAPropsSI(name, "P", 101_325, "P_w", 1500, "Vha", 0.85))];

        Assert.AreEqual(1, values.Distinct().Count());
    }

    [TestMethod]
    [DataRow("Vha")]
    [DataRow("Hha")]
    [DataRow("Uha")]
    [DataRow("Sha")]
    [DataRow("CV")]
    [DataRow("P_w")]
    [DataRow("Z")]
    [DataRow("speed_of_sound")]
    [DataRow("isentropic_exponent")]
    public void Names_without_alias_are_known(string name) =>
        Assert.IsTrue(CoolProp.TryHAPropsSI(name, "T", 300, "P", 101_325, "W", 0.01, out _));

    [TestMethod]
    public void The_list_of_names_is_complete()
    {
        Assert.AreEqual(52, CoolProp.HumidAirPropertyNames.Count);
        CollectionAssert.Contains(CoolProp.HumidAirPropertyNames.ToArray(), "WetBulb");
    }

    [TestMethod]
    [DataRow("Cp")]
    [DataRow("t")]
    [DataRow("")]
    public void Unknown_names_are_refused_because_upper_and_lower_case_matter(string name)
    {
        Assert.ThrowsException<UnknownPropertyException>(
            () => CoolProp.HAPropsSI(name, "T", 300, "P", 101_325, "W", 0.01));
        Assert.ThrowsException<UnknownPropertyException>(
            () => CoolProp.HAPropsSI("H", name, 300, "P", 101_325, "W", 0.01));
    }

    [TestMethod]
    public void The_order_of_the_inputs_does_not_matter()
    {
        double expected = CoolProp.HAPropsSI("H", "T", 300, "P", 101_325, "R", 0.4);

        Assert.AreEqual(expected, CoolProp.HAPropsSI("H", "P", 101_325, "R", 0.4, "T", 300));
        Assert.AreEqual(expected, CoolProp.HAPropsSI("H", "R", 0.4, "T", 300, "P", 101_325));
    }

    [TestMethod]
    public void An_input_is_returned_without_any_check()
    {
        Assert.AreEqual(1000, CoolProp.HAPropsSI("T", "T", 1000, "P", 101_325, "R", 55));
        Assert.AreEqual(1000, CoolProp.HAPropsSI("T_db", "T", 1000, "W", 0, "R", 55));
    }

    [TestMethod]
    [DataRow("W", DisplayName = "without a pressure")]
    [DataRow("P", DisplayName = "with two pressures")]
    public void Exactly_one_input_must_be_the_pressure(string name) =>
        Assert.ThrowsException<UnsupportedInputException>(() => CoolProp.HAPropsSI(
            "H", "T", 300, name, 101_325, name == "P" ? "P" : "R", 0.5));

    [TestMethod]
    public void The_function_agrees_with_the_state()
    {
        HumidAirState state = HumidAirState.At(
            101_325, HumidAirProperty.DryBulbTemperature, 300, HumidAirProperty.RelativeHumidity, 0.4);

        Assert.AreEqual(state.EnthalpyPerDryAir, CoolProp.HAPropsSI("H", "T", 300, "P", 101_325, "R", 0.4));
        Assert.AreEqual(state.Viscosity, CoolProp.HAPropsSI("M", "T", 300, "P", 101_325, "R", 0.4));
    }

    [TestMethod]
    public void The_Try_form_reports_a_failure_instead_of_throwing()
    {
        Assert.IsTrue(CoolProp.TryHAPropsSI("W", "T", 300, "P", 101_325, "R", 0.4, out double value));
        Assert.IsTrue(value > 0);

        Assert.IsFalse(CoolProp.TryHAPropsSI("W", "T", 1000, "P", 101_325, "R", 0.4, out value));
        Assert.AreEqual(0, value);
        Assert.IsFalse(CoolProp.TryHAPropsSI("Foo", "T", 300, "P", 101_325, "R", 0.4, out _));
    }

    [TestMethod]
    public void Messages_say_what_is_wrong()
    {
        var error = Assert.ThrowsException<OutOfRangeException>(
            () => CoolProp.HAPropsSI("W", "T", 1000, "P", 101_325, "R", 0.4));

        StringAssert.Contains(error.Message, "DryBulbTemperature");
        StringAssert.Contains(error.Message, "623.15");
        StringAssert.Contains(error.Message, "1000");
    }
}
