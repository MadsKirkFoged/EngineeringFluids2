using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Transport;

/// <summary>Tests the rules for states in which the method of corresponding states has no exact solution or no meaning.</summary>
[TestClass]
public class BlendedReferenceFluidTests
{
    [TestMethod]
    [DataRow("MM", DisplayName = "psi is negative at low density")]
    [DataRow("D5", DisplayName = "psi is negative at low density, as for MM")]
    public void A_fluid_with_coefficients_for_liquids_alone_has_the_viscosity_of_the_dilute_gas(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double temperature = 0.8 * fluid.Constant(Property.CriticalTemperature);
        double critical = fluid.Constant(Property.CriticalMolarDensity);

        PureFluidState dilute = fluid.StateAt(Property.Temperature, temperature, Property.MolarDensity, 1e-9);
        PureFluidState vapour = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1);

        Assert.IsTrue(vapour.MolarDensity < 0.1 * critical);
        AssertAreClose(dilute.Viscosity, vapour.Viscosity, 1e-12);
    }

    [TestMethod]
    [DataRow("MM")]
    [DataRow("D5")]
    public void Its_dense_vapour_is_refused(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        PureFluidState vapour = fluid.StateAt(
            Property.Temperature, 0.95 * fluid.Constant(Property.CriticalTemperature), Property.MolarQuality, 1);

        var error = Assert.ThrowsException<OutOfRangeException>(() => vapour.Viscosity);

        StringAssert.Contains(error.Message, "known for the dilute gas and for the liquid");
    }

    [TestMethod]
    public void A_liquid_is_refused_where_the_reference_fluid_would_be_solid()
    {
        PureFluidModel fluid = Fluid.LoadPure("R1243zf");

        double warm = fluid.StateAt(Property.Temperature, 160, Property.MolarQuality, 0).Viscosity;
        var error = Assert.ThrowsException<OutOfRangeException>(
            () => fluid.StateAt(Property.Temperature, 125, Property.MolarQuality, 0).Viscosity);

        Assert.IsTrue(warm is > 1e-3 and < 3e-3, $"{warm} Pa·s");
        StringAssert.Contains(error.Message, "R134a would be solid");
    }

    /// <summary>
    /// The equation of nitrogen has two solutions for a very cold liquid, and one of them is a state that cannot exist, because
    /// its pressure falls with the density. A search that starts at the simple rule finds this one for MDM at 210 K.
    /// </summary>
    [TestMethod]
    public void A_stable_liquid_corresponds_to_a_stable_one()
    {
        PureFluidModel nitrogen = Fluid.LoadPure("Nitrogen");
        PureFluidModel siloxane = Fluid.LoadPure("MDM");
        PureFluidState cold = siloxane.StateAt(Property.Temperature, 201, Property.MolarQuality, 0);

        ConformalState wrong = cold.FindConformalState(nitrogen);
        double slope = nitrogen.Transport.StateAt(wrong.Temperature, wrong.MolarDensity).PressurePerDensity;
        double[] viscosities = [.. new[] { 199, 201, 203 }.Select(temperature => siloxane.StateAt(
            Property.Temperature, temperature, Property.MolarQuality, 0).Viscosity)];

        Assert.IsTrue(slope < 0, "The rule is tested at a state that needs it.");
        AssertAreClose(Math.Sqrt(viscosities[0] * viscosities[2]), viscosities[1], 0.01);
    }

    /// <summary>
    /// The viscosity stays smooth around the critical point, although the reference fluid would often separate into liquid and
    /// vapour there. For MD2M at its critical temperature, the search finds a wrong solution far away if this one is not accepted.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(AddedCorrespondingStates))]
    public void The_viscosity_is_smooth_next_to_the_critical_point(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name, AddedModelsList.Newer);
        double criticalTemperature = fluid.Constant(Property.CriticalTemperature);
        double criticalDensity = fluid.Constant(Property.CriticalMolarDensity);

        foreach (double temperature in new[] { 1, 1.001, 1.0025, 1.005, 1.01, 1.02 })
        {
            double[] logarithms = [.. Enumerable.Range(0, 81).Select(i => Math.Log(fluid.StateAt(
                Property.Temperature, temperature * criticalTemperature,
                Property.MolarDensity, (0.6 + 0.01 * i) * criticalDensity).Viscosity))];
            for (int i = 1; i < logarithms.Length - 1; i++)
            {
                double bend = logarithms[i - 1] - 2 * logarithms[i] + logarithms[i + 1];
                Assert.IsTrue(Math.Abs(bend) < 0.001, InvariantText.Of($"{temperature} Tc, point {i}: {bend}"));
            }
        }
    }

    /// <summary>All fluids with the method, apart from those whose dense vapour is refused.</summary>
    public static IEnumerable<object[]> AddedCorrespondingStates =>
        from fluid in AddedModelsList.Fluids
        where Fluid.LoadPure(fluid, AddedModelsList.Newer).Transport.MayBeIncomplete && fluid is not ("MM" or "D5")
        select new object[] { fluid };

    /// <summary>The boiling liquid and its vapour have both properties almost up to the critical point.</summary>
    [TestMethod]
    [DataRow("Chlorine")]
    [DataRow("VinylChloride")]
    [DataRow("R13I1")]
    [DataRow("n-Perfluorobutane")]
    [DataRow("R236EA")]
    public void Boiling_fluids_have_values_up_to_the_critical_point(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name, AddedModelsList.Newer);
        double critical = fluid.Constant(Property.CriticalTemperature);

        PureFluidState[] liquid = [.. new[] { 0.98, 0.99, 0.995, 0.999 }.Select(
            temperature => fluid.StateAt(Property.Temperature, temperature * critical, Property.MolarQuality, 0))];
        PureFluidState[] vapour = [.. liquid.Select(
            state => fluid.StateAt(Property.Temperature, state.Temperature, Property.MolarQuality, 1))];

        for (int i = 1; i < liquid.Length; i++)
        {
            Assert.IsTrue(liquid[i].Viscosity < liquid[i - 1].Viscosity);
            Assert.IsTrue(vapour[i].Viscosity > vapour[i - 1].Viscosity);
            Assert.IsTrue(liquid[i].Viscosity > vapour[i].Viscosity);
            Assert.IsTrue(liquid[i].ThermalConductivity > 0 && vapour[i].ThermalConductivity > 0);
        }
    }

    /// <summary>The coefficients of CoolProp are used as CoolProp does it, also in a gas.</summary>
    [TestMethod]
    public void The_rule_for_gases_holds_for_added_models_alone()
    {
        Assert.IsFalse(Fluid.LoadPure("R22").Transport.MayBeIncomplete);
        Assert.IsTrue(Fluid.LoadPure("R22").Transport.HaveEstimates);
        Assert.IsTrue(Fluid.LoadPure("Propyne").Transport.MayBeIncomplete);
        Assert.IsFalse(Fluid.LoadPure("Propyne").Transport.HaveEstimates);
    }
}
