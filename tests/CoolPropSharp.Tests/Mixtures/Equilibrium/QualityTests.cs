using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>Checks bubble points, dew points and the states between them.</summary>
[TestClass]
public sealed class QualityTests
{
    [TestMethod]
    public void The_bubble_pressure_is_that_of_the_original()
    {
        // Recorded from the CoolProp 8.1.0 DLL.
        MixtureState state = SampleMixtures.MethaneEthane.StateAt(Property.Temperature, 200, Property.MolarQuality, 0);

        EquilibriumAssert.AreClose(2638842.645818201, state.Pressure, 2e-7);
        Assert.AreEqual(0.0, state.VapourQuality);
        EquilibriumAssert.IsEquilibrium(state);
    }

    [TestMethod]
    public void The_temperature_of_a_boiling_mixture_is_that_of_the_original()
    {
        // Recorded from the CoolProp 8.1.0 DLL.
        MixtureState state = SampleMixtures.MethaneEthane.StateAt(Property.Pressure, 0.5e6, Property.MolarQuality, 0.4);

        EquilibriumAssert.AreClose(167.20688424484612, state.Temperature, 1e-7);
        EquilibriumAssert.IsEquilibrium(state);
    }

    [TestMethod]
    [DataRow(false, 176.68637176640144, 249.6083558716196)]
    [DataRow(true, 176.67980912845317, 249.6219815516662)]
    public void Bubble_and_dew_temperature_are_those_of_the_original(bool isGerg, double bubble, double dew)
    {
        // Recorded from the CoolProp 8.1.0 DLL at 2 MPa.
        MixtureModel mixture = isGerg ? SampleMixtures.LightGasOfGerg : SampleMixtures.LightGas;

        EquilibriumAssert.AreClose(
            bubble, mixture.StateAt(Property.Pressure, 2e6, Property.MolarQuality, 0).Temperature, 1e-7);
        EquilibriumAssert.AreClose(
            dew, mixture.StateAt(Property.Pressure, 2e6, Property.MolarQuality, 1).Temperature, 1e-7);
    }

    [TestMethod]
    public void A_saturated_phase_has_the_composition_of_the_mixture()
    {
        MixtureState bubble = SampleMixtures.LightGas.StateAt(Property.Temperature, 220, Property.MolarQuality, 0);
        MixtureState dew = SampleMixtures.LightGas.StateAt(Property.Temperature, 220, Property.MolarQuality, 1);

        for (int i = 0; i < 3; i++)
        {
            Assert.AreEqual(SampleMixtures.LightGas.Composition[i], bubble.Liquid!.Model.Composition[i], 1e-14);
            Assert.AreEqual(SampleMixtures.LightGas.Composition[i], dew.Vapour!.Model.Composition[i], 1e-14);
        }

        Assert.IsTrue(bubble.Pressure > dew.Pressure);
    }

    [TestMethod]
    [DataRow("Methane 0.6 n-Decane 0.4", 300.0)]
    [DataRow("Hydrogen 0.02 Methane 0.98", 150.0)]
    [DataRow("Nitrogen 0.5 Argon 0.5", 100.0)]
    [DataRow("R32 0.3 R125 0.2 R134a 0.5", 280.0)]
    [DataRow("Ethanol 0.5 Water 0.5", 350.0)]
    public void The_pressure_falls_from_the_bubble_point_to_the_dew_point(string mixture, double temperature)
    {
        MixtureModel model = SampleMixtures.Parse(mixture);
        double last = double.PositiveInfinity;
        foreach (double quality in (double[])[0, 0.1, 0.5, 0.9, 1])
        {
            MixtureState state = model.StateAt(Property.Temperature, temperature, Property.MolarQuality, quality);

            EquilibriumAssert.IsEquilibrium(state);
            Assert.AreEqual(quality, state.VapourQuality!.Value, 1e-12);
            Assert.IsTrue(state.Pressure < last);
            last = state.Pressure;
        }
    }

    [TestMethod]
    public void The_mass_quality_is_converted_with_the_molar_masses_of_both_phases()
    {
        // Recorded from the CoolProp 8.1.0 DLL: a mass quality of 0.5 at 200 K is a molar quality of 0.59036. With a single
        // molar mass for the whole mixture, both would be equal.
        MixtureState state = SampleMixtures.MethaneEthane.StateAt(Property.Temperature, 200, Property.MassQuality, 0.5);

        Assert.AreEqual(0.5903625430082085, state.VapourQuality!.Value, 1e-7);
        Assert.AreEqual(0.5, state[Property.MassQuality], 1e-10);
        MixtureState again = SampleMixtures.MethaneEthane.StateAt(
            Property.Pressure, state.Pressure, Property.MassQuality, 0.5);
        EquilibriumAssert.AreClose(200, again.Temperature, 1e-9);
    }

    [TestMethod]
    [DataRow("Methane 0.927 n-Heptane 0.073", 157.96, 822058.0)]
    [DataRow("Hydrogen 0.36 IsoButane 0.4 CarbonMonoxide 0.24", 162.92, 2.7e6)]
    public void The_mass_quality_is_found_where_other_qualities_would_need_a_third_phase(
        string mixture, double temperature, double pressure)
    {
        MixtureModel model = SampleMixtures.Parse(mixture);
        MixtureState known = model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        MixtureState state = model.StateAt(
            Property.Pressure, pressure, Property.MassQuality, known[Property.MassQuality]);

        EquilibriumAssert.IsEquilibrium(state);
        Assert.AreEqual(known[Property.MassQuality], state[Property.MassQuality], 1e-8);
    }

    [TestMethod]
    public void A_dew_point_above_the_critical_temperature_of_the_mixture_is_found()
    {
        // Recorded from the CoolProp 8.1.0 DLL. The mixture boils only in a narrow range of pressures here.
        MixtureModel gas = GergModel.Create(
            GergEdition.Gerg2004,
            ["methane", "nitrogen", "carbondioxide", "ethane"],
            new Composition(0.922447, 0.048462, 0.025851, 0.00324));

        MixtureState state = gas.StateAt(Property.Temperature, 178.25333125583168, Property.MolarQuality, 1);

        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.AreClose(2843320.4673204077, state.Pressure, 1e-6);
    }

    [TestMethod]
    public void The_dew_point_of_a_wet_gas_is_found_although_colder_solutions_without_liquid_water_exist()
    {
        MixtureState state = SampleMixtures.Parse("Helium 0.597853 Water 0.402147")
            .StateAt(Property.Pressure, 2191893.131396371, Property.MolarQuality, 1);

        // The liquid is almost pure water. Its vapour pressure is close to the share of water in the pressure of the gas.
        EquilibriumAssert.IsEquilibrium(state);
        double pressureOfWater = Fluid.LoadPure("Water")
            .StateAt(Property.Temperature, state.Temperature, Property.MolarQuality, 0).Pressure;
        EquilibriumAssert.AreClose(0.402147 * state.Pressure, pressureOfWater, 0.1);
    }

    [TestMethod]
    public void At_a_very_high_pressure_both_phases_can_be_dense()
    {
        // Recorded from the CoolProp 8.1.0 DLL. The "vapour" is hydrogen with 38058 mol/m3.
        MixtureModel mixture = SampleMixtures.Parse("Hydrogen 0.577254629684437 n-Decane 0.422745370315563");

        MixtureState state = mixture.StateAt(
            Property.Temperature, 313.9230991066291, Property.MolarQuality, 0.32286152444913124);

        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.AreClose(237746282.102952, state.Pressure, 1e-7);
    }

    [TestMethod]
    public void The_two_phase_pressure_of_a_pure_fluid_is_the_limit_of_a_mixture_with_a_trace()
    {
        MixtureModel almostPure = SampleMixtures.Parse("Methane 0.99999999 Ethane 0.00000001");
        double pressure = Fluid.LoadPure("Methane").StateAt(Property.Temperature, 150, Property.MolarQuality, 0).Pressure;

        MixtureState state = almostPure.StateAt(Property.Temperature, 150, Property.MolarQuality, 0);

        EquilibriumAssert.AreClose(pressure, state.Pressure, 1e-5);
    }

    [TestMethod]
    public void An_absent_component_stays_absent()
    {
        MixtureModel three = MultiFluidModel.Create(["Methane", "Nitrogen", "Ethane"], new Composition(0.5, 0, 0.5));
        MixtureState expected = SampleMixtures.MethaneEthane.StateAt(Property.Temperature, 200, Property.MolarQuality, 0.3);

        MixtureState state = three.StateAt(Property.Temperature, 200, Property.MolarQuality, 0.3);

        EquilibriumAssert.AreClose(expected.Pressure, state.Pressure, 1e-10);
        Assert.AreEqual(0.0, state.Vapour!.Model.Composition[1]);
    }

    /// <summary>
    /// The highest pressure of the bubble points is 2.96 MPa, at about 575 K. Just below it, there are two of them. The first
    /// temperature is recorded from the CoolProp 8.1.0 DLL. The other bubble point is at 588.937 K.
    /// </summary>
    [TestMethod]
    public void Of_two_bubble_points_with_the_same_pressure_the_colder_one_is_returned()
    {
        var mixture = (MixtureModel)Fluid.Load("SRK::R123[0.578880]&D6[0.421120]");
        const double Pressure = 2909146.168751329;

        MixtureState state = mixture.StateAt(Property.Pressure, Pressure, Property.MolarQuality, 0);

        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.AreClose(560.6489886, state.Temperature, 1e-7);
        MixtureState warmer = mixture.StateAt(Property.Temperature, 588.9369817, Property.MolarQuality, 0);
        EquilibriumAssert.AreClose(Pressure, warmer.Pressure, 1e-6);
    }

    /// <summary>
    /// Almost pure hydrogen and almost pure methane would be in equilibrium at 76.2 MPa. But then a methane with 24 % of
    /// hydrogen has a tangent plane distance of -0.013, so the mixture forms other phases there.
    /// </summary>
    [TestMethod]
    public void A_third_phase_between_the_other_two_is_not_overlooked()
    {
        var mixture = (MixtureModel)Fluid.Load("HEOS::Hydrogen-SRK[0.682645]&Methane[0.317355]");

        MixtureState stable = mixture.StateAt(Property.Temperature, 61, Property.Pressure, 76.2e6);

        EquilibriumAssert.IsEquilibrium(stable);
        Assert.AreEqual(0.589, stable.VapourQuality!.Value, 1e-3);
        var error = Assert.ThrowsException<SolutionNotFoundException>(
            () => mixture.StateAt(Property.Temperature, 61, Property.MolarQuality, 0.6771848786228907));
        StringAssert.Contains(error.Message, "third phase");
    }

    [TestMethod]
    public void Above_the_highest_boiling_temperature_the_quality_is_refused_with_a_reason()
    {
        var error = Assert.ThrowsException<SolutionNotFoundException>(
            () => SampleMixtures.MethaneEthane.StateAt(Property.Temperature, 290, Property.MolarQuality, 0.5));

        StringAssert.Contains(error.Message, "highest one");
    }

    /// <summary>One component has no region of two phases at a given temperature and pressure, only its boiling curve.</summary>
    [TestMethod]
    [DataRow(Property.Temperature, 0.999 * 647.096)]
    [DataRow(Property.Pressure, 0.999 * 22.064e6)]
    public void A_mixture_of_one_component_boils_like_the_pure_fluid(Property known, double value)
    {
        var options = new MixtureOptions { UseUniversalGasConstant = false }; // Otherwise the pressure differs by 1e-5.
        MixtureState mixture = MultiFluidModel.Create(["Water"], new Composition(1), options)
            .StateAt(known, value, Property.MolarQuality, 0.5);
        PureFluidState pure = Fluid.LoadPure("Water").StateAt(known, value, Property.MolarQuality, 0.5);

        Close.AssertAreClose(pure.Temperature, mixture.Temperature, 1e-9);
        Close.AssertAreClose(pure.Pressure, mixture.Pressure, 1e-9);
        Close.AssertAreClose(pure.MolarDensity, mixture.MolarDensity, 1e-7);
    }
}
