using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Transport;

/// <summary>Tests which states have transport properties and a surface tension.</summary>
[TestClass]
public class TransportOfStatesTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property Q = Property.MolarQuality;

    [TestMethod]
    [DataRow(Property.Viscosity)]
    [DataRow(Property.ThermalConductivity)]
    [DataRow(Property.PrandtlNumber)]
    public void A_mixture_of_liquid_and_vapour_has_no_transport_properties(Property property)
    {
        PureFluidState mixture = Fluid.LoadPure("Water").StateAt(T, 400, Q, 0.5);

        var error = Assert.ThrowsException<PropertyNotAvailableException>(() => mixture[property]);

        StringAssert.Contains(error.Message, "vapour quality 0.5");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void A_quality_that_is_almost_0_or_1_counts_as_saturated(double quality)
    {
        PureFluidModel water = Fluid.LoadPure("Water");
        double rounded = Math.Abs(quality - 1e-10);

        double expected = water.StateAt(T, 400, Q, quality).Viscosity;

        AssertAreClose(expected, water.StateAt(T, 400, Q, rounded).Viscosity, 1e-6);
    }

    [TestMethod]
    [DataRow("Water")]
    [DataRow("R134a")]
    [DataRow("Methane")]
    [DataRow("R22")]
    public void The_Prandtl_number_follows_from_the_other_properties(string fluid)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(T, 300, P, 1e5);

        double expected = state[Property.MassIsobaricHeatCapacity] * state.Viscosity / state.ThermalConductivity;

        AssertAreClose(expected, state[Property.PrandtlNumber], 1e-15);
    }

    /// <summary>A state remembers its viscosity, because the conductivity needs it too.</summary>
    [TestMethod]
    [DataRow("Water")]
    [DataRow("n-Propane")]
    [DataRow("R22")]
    public void The_order_in_which_transport_properties_are_asked_for_has_no_meaning(string fluid)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        PureFluidState one = model.StateAt(T, 300, P, 1e5);
        PureFluidState other = model.StateAt(T, 300, P, 1e5);

        (double viscosity, double conductivity) = (one.Viscosity, one.ThermalConductivity);

        Assert.AreEqual(conductivity, other.ThermalConductivity);
        Assert.AreEqual(viscosity, other.Viscosity);
    }

    [TestMethod]
    public void A_fluid_without_data_says_so()
    {
        PureFluidState state = Fluid.LoadPure("R113").StateAt(T, 300, P, 1e5);

        var error = Assert.ThrowsException<PropertyNotAvailableException>(() => state.Viscosity);

        Assert.AreEqual("There is no viscosity model for R113.", error.Message);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state.ThermalConductivity);
    }

    /// <summary>
    /// The data of water are a fit by Mulero et al. The equation of IAPWS R1-76(2014) is an independent check. The two
    /// differ by up to 1 % at high temperatures.
    /// </summary>
    [TestMethod]
    [DataRow(293.15)]
    [DataRow(373.15)]
    [DataRow(573.15)]
    public void The_surface_tension_of_water_is_close_to_the_IAPWS_equation(double temperature)
    {
        double distance = 1 - temperature / 647.096;
        double expected = 235.8e-3 * Math.Pow(distance, 1.256) * (1 - 0.625 * distance);

        PureFluidState boiling = Fluid.LoadPure("Water").StateAt(T, temperature, Q, 0);

        AssertAreClose(expected, boiling[Property.SurfaceTension], 0.011);
    }

    /// <summary>Recorded from the original DLL, version 8.1.0.</summary>
    [TestMethod]
    public void The_surface_tension_does_not_depend_on_the_quality()
    {
        PureFluidModel fluid = Fluid.LoadPure("R134a");

        AssertAreClose(0.011871134568641369, fluid.StateAt(T, 270, Q, 0)[Property.SurfaceTension], 1e-14);
        AssertAreClose(0.011871134568641369, fluid.StateAt(T, 270, Q, 0.3)[Property.SurfaceTension], 1e-14);
        AssertAreClose(4.790426100180139e-7, fluid.StateAt(T, 374.18, Q, 1)[Property.SurfaceTension], 1e-10);
    }

    [TestMethod]
    public void The_surface_tension_can_be_asked_with_the_temperature_alone()
    {
        PureFluidModel fluid = Fluid.LoadPure("R134a");

        double fromTemperature = fluid.SaturationAncillary(Property.SurfaceTension, 0, T, 270);

        Assert.AreEqual(fluid.StateAt(T, 270, Q, 0)[Property.SurfaceTension], fromTemperature);
    }

    [TestMethod]
    public void A_single_phase_has_no_surface_tension()
    {
        PureFluidModel fluid = Fluid.LoadPure("R134a");

        Assert.ThrowsException<PropertyNotAvailableException>(
            () => fluid.StateAt(T, 300, P, 1e5)[Property.SurfaceTension]);
        Assert.ThrowsException<OutOfRangeException>(
            () => fluid.SaturationAncillary(Property.SurfaceTension, 0, T, 400));
    }

    [TestMethod]
    public void PropsSI_knows_the_transport_properties()
    {
        PureFluidState state = Fluid.LoadPure("Water").StateAt(T, 300, P, 1e5);

        Assert.AreEqual(state.Viscosity, CoolProp.PropsSI("V", "T", 300, "P", 1e5, "Water"));
        Assert.AreEqual(state.Viscosity, CoolProp.PropsSI("viscosity", "T", 300, "P", 1e5, "Water"));
        Assert.AreEqual(state.ThermalConductivity, CoolProp.PropsSI("L", "T", 300, "P", 1e5, "Water"));
        Assert.AreEqual(state[Property.PrandtlNumber], CoolProp.PropsSI("Prandtl", "T", 300, "P", 1e5, "Water"));
    }
}
