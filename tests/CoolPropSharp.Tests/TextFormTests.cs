using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests;

/// <summary>What a debugger or a string with a state in it shows.</summary>
[TestClass]
public class TextFormTests
{
    [TestMethod]
    [DataRow("Water", 300, 101_325, "Water, 300 K, 101325 Pa, Liquid")]
    [DataRow("IF97::Water", 500, 101_325, "Water, 500 K, 101325 Pa, Gas")]
    [DataRow("INCOMP::MEG[0.3]", 300, 101_325, "MEG with 30 % by mass, 300 K, 101325 Pa, Liquid")]
    [DataRow("BOLLENGIER::Water", 300, 1e9, "Water, 300 K, 1E+09 Pa, Liquid")]
    public void A_state_shows_fluid_temperature_pressure_and_phase(
        string fluid, double temperature, double pressure, string expected)
    {
        FluidModel model = Fluid.Load(fluid);

        Assert.AreEqual(
            expected, model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure).ToString());
    }

    [TestMethod]
    public void A_mixture_of_liquid_and_vapour_shows_its_vapour_quality() => StringAssert.EndsWith(
        Fluid.Load("Water").StateAt(Property.Temperature, 400, Property.MolarQuality, 0.25).ToString(),
        "TwoPhase with vapour quality 0.25");

    [TestMethod]
    public void A_model_shows_its_name() => Assert.AreEqual("n-Propane", Fluid.Load("Propane").ToString());
}
