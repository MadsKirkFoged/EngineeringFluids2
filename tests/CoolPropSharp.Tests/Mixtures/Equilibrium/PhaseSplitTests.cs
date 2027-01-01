using CoolPropSharp.Mixtures.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>Checks which phases a mixture forms at given temperature and pressure.</summary>
[TestClass]
public sealed class PhaseSplitTests
{
    [TestMethod]
    public void A_boiling_mixture_splits_as_in_the_original()
    {
        // Recorded from the CoolProp 8.1.0 DLL.
        MixtureState state = At(SampleMixtures.MethaneEthane, 200, 0.5e6);

        Assert.AreEqual(0.8844094806949989, state.VapourQuality!.Value, 1e-7);
        EquilibriumAssert.AreClose(364.22651939810737, state.MolarDensity, 1e-7);
        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.IsStable(state.Liquid!);
    }

    [TestMethod]
    [DataRow(false, 0.6037584550078635, 0.35542643773775473)]
    [DataRow(true, 0.6039604474729509, 0.3551211021541679)]
    public void Three_components_split_as_in_the_original(bool isGerg, double quality, double methaneInLiquid)
    {
        // Recorded from the CoolProp 8.1.0 DLL.
        MixtureState state = At(isGerg ? SampleMixtures.LightGasOfGerg : SampleMixtures.LightGas, 200, 2e6);

        Assert.AreEqual(quality, state.VapourQuality!.Value, 1e-7);
        Assert.AreEqual(methaneInLiquid, state.Liquid!.Model.Composition[0], 1e-7);
        EquilibriumAssert.IsEquilibrium(state);
    }

    [TestMethod]
    public void A_mixture_of_all_GERG_components_splits_into_two_phases_in_equilibrium()
    {
        MixtureState state = At(SampleMixtures.EverythingInGerg, 360, 1e6);

        EquilibriumAssert.IsEquilibrium(state);
    }

    [TestMethod]
    [DataRow(300.0, 5e6, Phase.Gas)]
    [DataRow(150.0, 5e6, Phase.Liquid)]
    [DataRow(300.0, 1e7, Phase.Gas)]
    public void A_stable_mixture_stays_uniform(double temperature, double pressure, Phase expected)
    {
        MixtureState state = At(SampleMixtures.MethaneEthane, temperature, pressure);

        Assert.AreEqual(expected, state.Phase);
        Assert.IsNull(state.VapourQuality);
        EquilibriumAssert.IsStable(state);
    }

    [TestMethod]
    [DataRow("Methane 0.9 n-Decane 0.1", 300.0, 1e7)]
    [DataRow("Hydrogen 0.6 Methane 0.4", 120.0, 5e6)]
    [DataRow("Helium 0.3 Nitrogen 0.7", 100.0, 4e6)]
    [DataRow("Water 0.5 CarbonDioxide 0.5", 350.0, 5e6)]
    [DataRow("Water 0.2 Nitrogen 0.8", 320.0, 1e7)]
    [DataRow("Ethanol 0.5 Water 0.5", 360.0, 1.2e5)]
    public void Components_that_boil_at_very_different_temperatures_split(string mixture, double temperature, double pressure)
    {
        MixtureState state = At(SampleMixtures.Parse(mixture), temperature, pressure);

        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.IsStable(state.Liquid!);
    }

    [TestMethod]
    public void Close_to_the_critical_point_both_phases_are_found_although_they_are_almost_equal()
    {
        // The critical point is at 262.5286 K and 6.7617 MPa.
        MixtureState state = At(SampleMixtures.MethaneEthane, 262.5, 6.7585e6);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        Assert.IsTrue(state.Liquid!.MolarDensity < 1.3 * state.Vapour!.MolarDensity);
    }

    [TestMethod]
    public void Two_liquids_that_do_not_mix_are_found()
    {
        // Pentane dissolves little sulfur hexafluoride when it is cold.
        MixtureState state = At(SampleMixtures.Parse("n-Pentane 0.565 SulfurHexafluoride 0.435"), 223.333, 228787);

        EquilibriumAssert.IsEquilibrium(state);
        EquilibriumAssert.IsStable(state.Liquid!);
        Assert.IsTrue(state.Vapour!.MolarDensity > 9000, "The lighter phase is a liquid as well.");
    }

    [TestMethod]
    public void A_little_water_separates_from_light_gases()
    {
        // The search for a better phase starts far away from the one that forms here.
        MixtureModel mixture = GergModel.Create(
            GergEdition.Gerg2008,
            ["hydrogen", "argon", "water", "isopentane"],
            Composition.FromAmounts([0.33919, 0.23412, 0.10790, 0.31878]));

        MixtureState state = At(mixture, 225.061, 0.52957e6);

        EquilibriumAssert.IsEquilibrium(state);
        Assert.AreEqual(0.57566, state.VapourQuality!.Value, 1e-4);
    }

    [TestMethod]
    public void Three_phases_are_refused_and_not_mistaken_for_two()
    {
        MixtureModel mixture = SampleMixtures.Parse("Hydrogen 0.3 Methane 0.3 HydrogenSulfide 0.4");

        var error = Assert.ThrowsException<SolutionNotFoundException>(() => At(mixture, 133.1, 2.22e6));

        StringAssert.Contains(error.Message, "phases");
    }

    [TestMethod]
    public void The_equation_of_van_der_Waals_can_be_used_as_well()
    {
        var composition = new Composition(0.5, 0.2, 0.3);
        var solver = new MixtureSolver(new VanDerWaalsMixture(), composition, MixtureOptions.Default);

        MixtureFlashResult result = solver.Solve(Property.Temperature, 220, Property.Pressure, 2e6, imposedPhase: null);

        BoilingMixture boiling = result.Boiling!;
        for (int i = 0; i < composition.Count; i++)
        {
            Assert.AreEqual(LogFugacity(boiling.Liquid, i), LogFugacity(boiling.Vapour, i), 1e-10);
            double sum = (1 - boiling.Quality) * boiling.Liquid.Composition[i] + boiling.Quality * boiling.Vapour.Composition[i];
            Assert.AreEqual(composition[i], sum, 1e-14);
        }
    }

    /// <summary>From the formula on paper: ln phi_i = -ln(Z - B) + b_i/(v - b) - 2·sqrt(a·a_i)/(R·T·v).</summary>
    private static double LogFugacity(MixturePhase phase, int component)
    {
        (double temperature, double density) = (phase.Point.Temperature, phase.Point.Density);
        double rt = VanDerWaalsMixture.GasConstant * temperature;
        double b = phase.Composition.Average(VanDerWaalsMixture.CovolumeOf);
        double sqrtA = phase.Composition.Average(i => Math.Sqrt(VanDerWaalsMixture.AttractionOf(i)));
        double volume = 1 / density;
        return Math.Log(phase.Composition[component] * rt / (volume - b))
            + VanDerWaalsMixture.CovolumeOf(component) / (volume - b)
            - 2 * sqrtA * Math.Sqrt(VanDerWaalsMixture.AttractionOf(component)) / (rt * volume);
    }

    private static MixtureState At(MixtureModel mixture, double temperature, double pressure) =>
        mixture.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
}
