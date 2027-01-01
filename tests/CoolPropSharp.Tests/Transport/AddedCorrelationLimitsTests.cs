using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Transport;

/// <summary>Tests the added correlations at states where their formulas are delicate or have no meaning.</summary>
[TestClass]
public class AddedCorrelationLimitsTests
{
    /// <summary>
    /// A divisor of the ethanol correlation is the difference of two numbers, which are nearly equal in a dilute gas at the
    /// critical temperature. It must not become zero by rounding.
    /// </summary>
    [TestMethod]
    [DataRow(1e-12)]
    [DataRow(1e-9)]
    [DataRow(1e-6)]
    [DataRow(1e-3)]
    public void Dilute_ethanol_has_a_viscosity_at_the_critical_temperature(double density)
    {
        const double ReducingTemperature = 514.71;
        PureFluidModel ethanol = Fluid.LoadPure("Ethanol", AddedModelsList.Newer);
        double ViscosityAt(double temperature) =>
            ethanol.StateAt(Property.Temperature, temperature, Property.MolarDensity, density).Viscosity;

        double neighbours = (ViscosityAt(ReducingTemperature - 1) + ViscosityAt(ReducingTemperature + 1)) / 2;

        AssertAreClose(neighbours, ViscosityAt(ReducingTemperature), 1e-5);
    }

    /// <summary>
    /// Argon of this density is solid at its triple-point temperature. The correlation has a pole there and gives a negative
    /// viscosity beyond it.
    /// </summary>
    [TestMethod]
    [DataRow(Property.Viscosity)]
    [DataRow(Property.PrandtlNumber)]
    public void An_added_model_never_gives_a_negative_value(Property property)
    {
        PureFluidState solid = Fluid.LoadPure("Argon", AddedModelsList.Newer).StateAt(
            Property.Temperature, 83.806, Property.MolarDensity, 43306);

        var error = Assert.ThrowsException<OutOfRangeException>(() => solid[property]);

        StringAssert.Contains(error.Message, "outside its range");
    }

    /// <summary>The models of CoolProp give the number of the original, even where it has no meaning.</summary>
    [TestMethod]
    public void A_model_of_CoolProp_is_not_checked()
    {
        PureFluidState state = Fluid.LoadPure("R11").StateAt(
            Property.Temperature, 462.4559170991629, Property.MolarDensity, 12680.46491410487);

        Assert.IsTrue(state.Viscosity < 0);
    }
}
