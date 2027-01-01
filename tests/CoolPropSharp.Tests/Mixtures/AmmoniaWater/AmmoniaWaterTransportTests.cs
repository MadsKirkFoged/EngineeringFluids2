using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.AmmoniaWater;

/// <summary>Compares viscosity and thermal conductivity of <see cref="AmmoniaWaterModel"/> with measurements.</summary>
[TestClass]
public sealed class AmmoniaWaterTransportTests
{
    /// <summary>
    /// M. J. W. Frank, J. A. M. Kuipers and W. P. M. van Swaaij, J. Chem. Eng. Data 41 (1996) 297, Table 3. The method is good for
    /// little ammonia, but does not follow the rise of the viscosity with more of it.
    /// </summary>
    [TestMethod]
    [DataRow(0.0, 293, 1.00, 0.005)]
    [DataRow(0.0, 303, 0.80, 0.007)]
    [DataRow(0.0, 313, 0.65, 0.015)]
    [DataRow(0.053, 293, 1.09, 0.03)]
    [DataRow(0.053, 303, 0.86, 0.03)]
    [DataRow(0.053, 313, 0.69, 0.03)]
    [DataRow(0.105, 293, 1.16, 0.05)]
    [DataRow(0.105, 303, 0.92, 0.05)]
    [DataRow(0.105, 313, 0.72, 0.05)]
    [DataRow(0.157, 293, 1.21, 0.10)]
    [DataRow(0.157, 303, 0.97, 0.10)]
    [DataRow(0.157, 313, 0.75, 0.10)]
    [DataRow(0.209, 293, 1.26, 0.16)]
    [DataRow(0.209, 303, 1.00, 0.16)]
    [DataRow(0.209, 313, 0.79, 0.16)]
    public void The_viscosity_of_the_liquid_is_close_to_measurements(
        double ammonia, double temperature, double measured, double tolerance)
    {
        MixtureState liquid = StateOf(ammonia, temperature, 3e5);

        Close.AssertAreClose(measured, liquid.Viscosity * 1e3, tolerance);
    }

    /// <summary>
    /// Every tenth measurement in Table 8 of F. N. Shamsetdinov et al., Int. J. Refrig. 36 (2013) 1347. The average deviation from all
    /// 320 liquid states of the table is 2.8 %, the largest one 10.4 %. The authors state 2.6 % on average for their equation.
    /// </summary>
    [TestMethod]
    [DataRow(0.1905, 20.265, 293.35, 0.5172)]
    [DataRow(0.1905, 20.265, 293.42, 0.5040)]
    [DataRow(0.1905, 2.077, 302.57, 0.5120)]
    [DataRow(0.1905, 10.133, 327.40, 0.5728)]
    [DataRow(0.2683, 0.101, 278.00, 0.4247)]
    [DataRow(0.2683, 0.101, 281.95, 0.4303)]
    [DataRow(0.2683, 0.101, 281.97, 0.4293)]
    [DataRow(0.2683, 0.101, 284.17, 0.4467)]
    [DataRow(0.2683, 0.101, 293.18, 0.4589)]
    [DataRow(0.2683, 10.133, 352.75, 0.6398)]
    [DataRow(0.3002, 10.133, 287.43, 0.4108)]
    [DataRow(0.3002, 20.265, 303.93, 0.4529)]
    [DataRow(0.3002, 10.133, 324.04, 0.5053)]
    [DataRow(0.3002, 20.265, 324.15, 0.5391)]
    [DataRow(0.4990, 15.199, 294.84, 0.3865)]
    [DataRow(0.4990, 5.066, 353.35, 0.5768)]
    [DataRow(0.4990, 15.199, 354.09, 0.5828)]
    [DataRow(0.5030, 5.066, 305.21, 0.4131)]
    [DataRow(0.5030, 15.199, 307.20, 0.4158)]
    [DataRow(0.5030, 5.066, 329.94, 0.4730)]
    [DataRow(0.6704, 15.199, 290.49, 0.3758)]
    [DataRow(0.6704, 5.066, 302.68, 0.3890)]
    [DataRow(0.6704, 15.199, 304.03, 0.4175)]
    [DataRow(0.6704, 5.066, 330.10, 0.4640)]
    [DataRow(0.6704, 5.066, 355.82, 0.5199)]
    [DataRow(0.7832, 10.133, 295.35, 0.4053)]
    [DataRow(0.7832, 20.265, 327.99, 0.4428)]
    [DataRow(0.7832, 10.133, 349.74, 0.4540)]
    [DataRow(0.7832, 20.265, 351.70, 0.4792)]
    [DataRow(0.9178, 10.133, 295.04, 0.4340)]
    [DataRow(0.9178, 20.265, 328.87, 0.4621)]
    [DataRow(0.9178, 15.199, 329.96, 0.4562)]
    public void The_conductivity_of_the_liquid_is_close_to_measurements(
        double ammonia, double megapascal, double temperature, double measured)
    {
        MixtureState liquid = StateOf(ammonia, temperature, megapascal * 1e6);

        Close.AssertAreClose(measured, liquid.ThermalConductivity, 0.105);
    }

    /// <summary>
    /// A thin gas of one component has the viscosity of the pure fluid. The published parameters alone would give 18 % more for ammonia.
    /// </summary>
    [TestMethod]
    [DataRow("Water", 0.0)]
    [DataRow("Ammonia", 1.0)]
    public void A_thin_gas_of_one_component_has_the_viscosity_of_the_pure_fluid(string name, double ammonia)
    {
        double expected = Fluid.LoadPure(name).StateAt(Property.Temperature, 450, Property.Pressure, 10).Viscosity;

        Close.AssertAreClose(expected, StateOf(ammonia, 450, 10).Viscosity, 1e-5);
    }

    /// <summary>With one component only, the conductivity of the liquid is that of the pure fluid.</summary>
    [TestMethod]
    [DataRow("Water", 0.0)]
    [DataRow("Ammonia", 1.0)]
    public void A_liquid_of_one_component_has_the_conductivity_of_the_pure_fluid(string name, double ammonia)
    {
        double expected = Fluid.LoadPure(name).StateAt(Property.Temperature, 320, Property.Pressure, 1e7).ThermalConductivity;

        Close.AssertAreClose(expected, StateOf(ammonia, 320, 1e7).ThermalConductivity, 1e-9);
    }

    [TestMethod]
    [DataRow(0.05)]
    [DataRow(0.4)]
    [DataRow(0.8)]
    public void The_order_of_the_components_does_not_matter(double ammonia)
    {
        MixtureModel reversed = (MixtureModel)Fluid.Load(FormattableString.Invariant($"Water[{1 - ammonia}]&Ammonia[{ammonia}]"));
        MixtureState expected = StateOf(ammonia, 300, 3e6);

        MixtureState state = reversed.StateAt(Property.Temperature, 300, Property.Pressure, 3e6);

        Assert.AreEqual("Water", reversed.Components[0]);
        Close.AssertAreClose(expected.Viscosity, state.Viscosity, 1e-10);
        Close.AssertAreClose(expected.ThermalConductivity, state.ThermalConductivity, 1e-10);
    }

    /// <summary>
    /// Pure ammonia evaporates below 1.4 MPa at 310 K. The conductivity of the mixture, which stays liquid, must not notice.
    /// </summary>
    [TestMethod]
    public void The_conductivity_of_the_liquid_does_not_jump_where_pure_ammonia_boils()
    {
        double boiling = Fluid.LoadPure("Ammonia")
            .StateAt(Property.Temperature, 310, Property.MolarQuality, 0).Pressure;

        double below = StateOf(0.3, 310, 0.999 * boiling).ThermalConductivity;
        double above = StateOf(0.3, 310, 1.001 * boiling).ThermalConductivity;

        Assert.IsTrue(boiling > 1.115e6);
        Close.AssertAreClose(below, above, 1e-3);
    }

    [TestMethod]
    [DataRow(277.0, 1e6)]
    [DataRow(357.0, 1e7)]
    [DataRow(300.0, 2.1e7)]
    public void The_conductivity_of_the_liquid_is_refused_outside_the_measurements(double temperature, double pressure)
    {
        MixtureState liquid = StateOf(0.3, temperature, pressure);

        var error = Assert.ThrowsException<OutOfRangeException>(() => liquid.ThermalConductivity);

        StringAssert.Contains(error.Message, "278 K to 356 K");
        Assert.IsTrue(liquid.Viscosity > 0);
    }

    [TestMethod]
    public void Both_phases_of_a_boiling_mixture_have_values_but_not_the_whole()
    {
        MixtureState boiling = AmmoniaWaterModel.Create(0.4)
            .StateAt(Property.Temperature, 330, Property.MolarQuality, 0.2);

        foreach (Property property in (Property[])[Property.Viscosity, Property.ThermalConductivity])
        {
            Assert.IsTrue(boiling.Liquid![property] > 5 * boiling.Vapour![property]);
            Assert.ThrowsException<PropertyNotAvailableException>(() => boiling[property]);
        }
    }

    private static MixtureState StateOf(double ammonia, double temperature, double pressure) =>
        AmmoniaWaterModel.Create(ammonia).StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
}
