using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.PureFluids;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Cubics;

/// <summary>What a mixture model offers besides the search for equilibria, which has its own tests.</summary>
[TestClass]
public sealed class CubicMixtureModelTests
{
    private static readonly CubicModel s_model = CubicModel.Create(
        CubicEquation.PengRobinson,
        [CubicFluid.Find("Methane"), CubicFluid.Find("Propane")],
        new Composition(0.6, 0.4));

    [TestMethod]
    public void Interaction_parameters_are_zero_until_they_are_set_and_symmetric()
    {
        CubicModel changed = s_model.WithInteraction(1, 0, 0.014);

        Assert.AreEqual(0, s_model.InteractionBetween(0, 1));
        Assert.AreEqual(0.014, changed.InteractionBetween(0, 1));
        Assert.AreEqual(0.014, changed.InteractionBetween(1, 0));
        Assert.AreEqual(0.014, changed.WithComposition(new Composition(0.5, 0.5)).InteractionBetween(0, 1));
        Assert.ThrowsException<ArgumentException>(() => s_model.WithInteraction(0, 0, 0.1));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => s_model.WithInteraction(0, 2, 0.1));
    }

    [TestMethod]
    public void A_mixture_can_be_created_from_the_names_of_its_components()
    {
        CubicModel model = CubicModel.Create(CubicEquation.PengRobinson, ["Methane", "Propane"], new Composition(0.6, 0.4));

        Assert.AreEqual(s_model.Name, model.Name);
        Assert.AreEqual(
            s_model.StateAt(Property.Temperature, 250, Property.MolarQuality, 0.3).Pressure,
            model.StateAt(Property.Temperature, 250, Property.MolarQuality, 0.3).Pressure);
        Assert.ThrowsException<UnknownFluidException>(() => CubicModel.Create(
            CubicEquation.PengRobinson, ["Methane", "Nothing"], new Composition(0.6, 0.4)));
    }

    [TestMethod]
    public void A_mixture_with_a_single_present_component_is_a_pure_fluid()
    {
        CubicModel propane = CubicModel.Create(CubicEquation.PengRobinson, CubicFluid.Find("Propane"));
        CubicModel onlyPropane = s_model.WithComposition(new Composition(0, 1));

        CubicState expected = propane.StateAt(Property.Temperature, 300, Property.MolarQuality, 0.3);
        CubicState actual = onlyPropane.StateAt(Property.Temperature, 300, Property.MolarQuality, 0.3);

        Close.AssertAreClose(expected.Pressure, actual.Pressure, 1e-13);
        Close.AssertAreClose(expected.MolarDensity, actual.MolarDensity, 1e-13);
        Close.AssertAreClose(expected[Property.MolarEnthalpy], actual[Property.MolarEnthalpy], 1e-11);
        Close.AssertAreClose(propane.Constant(Property.CriticalPressure), onlyPropane.Constant(Property.CriticalPressure), 0);
    }

    [TestMethod]
    public void Identical_components_behave_like_the_pure_fluid()
    {
        CubicFluid propane = CubicFluid.Find("Propane");
        CubicModel pure = CubicModel.Create(CubicEquation.SoaveRedlichKwong, propane);
        CubicModel twice = CubicModel.Create(
            CubicEquation.SoaveRedlichKwong, [propane, propane], new Composition(0.3, 0.7));

        double expected = pure.AtComposition.Equation.PressureAt(300, 10_500).Pressure;

        Close.AssertAreClose(expected, twice.AtComposition.Equation.PressureAt(300, 10_500).Pressure, 1e-12);
    }

    [TestMethod]
    public void The_ideal_gases_mix_with_a_gain_of_entropy()
    {
        const double R = 8.31446261815324;
        const double ThinGas = 1e-8;
        double EntropyOf(int component) => CubicModel.Create(CubicEquation.PengRobinson, s_model.Fluids[component])
            .AtComposition.Equation.At(300, ThinGas).Entropy;

        double mixture = s_model.AtComposition.Equation.At(300, ThinGas).Entropy;

        double gain = -R * (0.6 * Math.Log(0.6) + 0.4 * Math.Log(0.4));
        Assert.AreEqual(0.6 * EntropyOf(0) + 0.4 * EntropyOf(1) + gain, mixture, 1e-10);
    }

    [TestMethod]
    public void The_limits_are_those_of_the_original()
    {
        // From the DLL of CoolProp 8.1.0 for methane(0.6) and propane(0.4).
        Close.AssertAreClose(57.1692, s_model.Constant(Property.MinimumTemperature), 1e-12);
        Close.AssertAreClose(3698.9, s_model.Constant(Property.MaximumTemperature), 1e-12);
        Close.AssertAreClose(42512, s_model.Constant(Property.MinimumPressure), 1e-12);
        Close.AssertAreClose(459920000, s_model.Constant(Property.MaximumPressure), 1e-12);
    }

    [TestMethod]
    public void Energies_of_liquid_and_vapour_add_up()
    {
        // Recorded with the DLL of CoolProp 8.1.0 for SRK, 200 K and 5e5 Pa.
        CubicState state = BoilingMethaneWithEthane();
        double quality = state.VapourQuality!.Value;

        foreach (Property property in new[]
                 {
                     Property.MolarEnthalpy, Property.MolarEntropy, Property.MolarInternalEnergy, Property.MolarGibbsEnergy,
                 })
        {
            double sum = (1 - quality) * state.Liquid![property] + quality * state.Vapour![property];
            Close.AssertAreClose(sum, state[property], 1e-12);
        }

        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.SpeedOfSound]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state.FugacityCoefficientOf(0));
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => state.PartialDerivative(Property.Pressure, Property.Temperature, Property.MolarDensity));
    }

    /// <summary>Liquid and vapour that the original found for equal amounts of both components.</summary>
    internal static CubicState BoilingMethaneWithEthane()
    {
        const double Quality = 0.8755904800795562;
        CubicModel model = CubicModel.Create(
            CubicEquation.SoaveRedlichKwong,
            [CubicFluid.Find("Methane"), CubicFluid.Find("Ethane")],
            new Composition(0.5, 0.5));
        var liquid = new MixturePhase(
            new Composition(0.05805926579110142, 0.9419407342088987), new PhasePoint(200, 5e5, 16857.300490338468));
        var vapour = new MixturePhase(
            new Composition(0.5627937784010876, 0.43720622159891237), new PhasePoint(200, 5e5, 321.8361693216346));
        double density = 1 / ((1 - Quality) / liquid.Point.Density + Quality / vapour.Point.Density);
        return new CubicState(model, new MixtureFlashResult(
            new PhasePoint(200, 5e5, density), Phase.TwoPhase, new BoilingMixture(liquid, vapour, Quality)));
    }
}
