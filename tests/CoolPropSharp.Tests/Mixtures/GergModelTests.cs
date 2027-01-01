using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>Checks <see cref="GergModel"/> and <see cref="PureGergModel"/>.</summary>
[TestClass]
public sealed class GergModelTests
{
    private static readonly string[] s_names = ["methane", "ethane", "propane"];
    private static readonly Composition s_composition = new(0.7, 0.2, 0.1);

    [TestMethod]
    [DataRow(GergEdition.Gerg2004)]
    [DataRow(GergEdition.Gerg2008)]
    public void A_natural_gas_has_the_properties_of_the_original(GergEdition edition)
    {
        // Recorded from the CoolProp 8.1.0 DLL. Both editions are identical for these components.
        MixtureState state = GergModel.Create(edition, s_names, s_composition)
            .StateAt(Property.Pressure, 5e6, Property.Temperature, 300, Phase.Gas);

        AssertRelative(2447.1763104482693, state.MolarDensity, 1e-12);
        AssertRelative(343.40386223985143, state.SpeedOfSound, 1e-12);
        AssertRelative(57.124507164524026, state[Property.MolarIsobaricHeatCapacity], 1e-12);
        AssertRelative(-1530.5501937870406, state[Property.MolarEnthalpy], 1e-11);
        AssertRelative(-29.38436367917818, state[Property.MolarEntropy], 1e-11);
    }

    [TestMethod]
    [DataRow(GergEdition.Gerg2004, 18)]
    [DataRow(GergEdition.Gerg2008, 21)]
    public void Every_pair_of_components_has_parameters(GergEdition edition, int count)
    {
        IReadOnlyList<string> names = GergModel.ComponentsOf(edition);
        var everything = GergModel.Create(
            edition, names, Composition.FromAmounts([.. names.Select((_, i) => i + 1.0)]));

        MixtureState state = everything.StateAt(
            Property.Temperature, 400, Property.Pressure, 1e6, Phase.Gas);

        Assert.AreEqual(count, names.Count);
        Assert.IsTrue(state.MolarDensity > 0);
    }

    [TestMethod]
    [DataRow("methane")]
    [DataRow("water")]
    [DataRow("argon")]
    public void An_ideal_gas_has_no_enthalpy_and_entropy_at_25_degrees_and_1_atm(string name)
    {
        const double T = 298.15;
        const double P = 101_325;
        var gas = GergModel.Create(GergEdition.Gerg2008, [name], new Composition(1));
        double density = P / (gas.Constant(Property.GasConstant) * T);

        MixtureState state = gas.StateAt(Property.Temperature, T, Property.MolarDensity, density, Phase.Gas);

        Assert.AreEqual(0, state[Property.IdealGasMolarEnthalpy], 1e-9);
        Assert.AreEqual(0, state[Property.IdealGasMolarEntropy], 1e-12);
    }

    [TestMethod]
    public void Components_are_also_found_by_the_names_of_the_general_library()
    {
        var model = GergModel.Create(
            GergEdition.Gerg2008, ["CH4", "106-97-8", "R744"], new Composition(0.8, 0.1, 0.1));

        CollectionAssert.AreEqual(
            (string[])["methane", "n-butane", "carbondioxide"], model.Components.ToArray());
    }

    [TestMethod]
    public void A_fluid_that_is_not_a_component_is_refused_with_the_reason()
    {
        string MessageFor(GergEdition edition, string name) => Assert.ThrowsException<UnknownFluidException>(
            () => GergModel.Create(edition, ["methane", name], new Composition(0.5, 0.5))).Message;

        StringAssert.Contains(MessageFor(GergEdition.Gerg2008, "R134a"), "not a component");
        StringAssert.Contains(MessageFor(GergEdition.Gerg2004, "n-decane"), "of GERG-2008, but not of GERG-2004");
        StringAssert.Contains(MessageFor(GergEdition.Gerg2008, "Unobtainium"), "Unobtainium");
        StringAssert.Contains(MessageFor(GergEdition.Gerg2008, "Methane"), "twice");
    }

    [TestMethod]
    [DataRow(59.9)]
    [DataRow(700.1)]
    public void Temperatures_outside_the_published_range_are_refused(double temperature)
    {
        MixtureState StateWith(MixtureOptions options) => GergModel
            .Create(GergEdition.Gerg2008, s_names, s_composition, options)
            .StateAt(Property.Temperature, temperature, Property.MolarDensity, 1, Phase.Gas);

        Assert.ThrowsException<OutOfRangeException>(() => StateWith(MixtureOptions.Default));
        Assert.IsTrue(StateWith(new MixtureOptions { CheckLimits = false }).Pressure > 0);
    }

    [TestMethod]
    [DataRow(60.0)]
    [DataRow(700.0)]
    public void The_ends_of_the_published_range_belong_to_it(double temperature)
    {
        // For this composition, the average of both limits is 699.9999999999999 K.
        MixtureState state = GergModel
            .Create(GergEdition.Gerg2008, ["argon", "n-heptane"], new Composition(0.031313, 0.968687))
            .StateAt(Property.Temperature, temperature, Property.MolarDensity, 1, Phase.Gas);

        Assert.AreEqual(temperature, state.Temperature);
    }

    [TestMethod]
    public void The_density_of_a_thin_gas_is_found()
    {
        // Recorded from the CoolProp 8.1.0 DLL. An earlier version of this library gave up here.
        MixtureState state = GergModel
            .Create(GergEdition.Gerg2004, ["n-pentane", "oxygen"], new Composition(0.598072, 0.401928))
            .StateAt(Property.Temperature, 445.8948935474227, Property.Pressure, 2109.9390450401793, Phase.Gas);

        AssertRelative(0.5691566544757596, state.MolarDensity, 1e-12);
    }

    [TestMethod]
    public void The_gas_constant_is_always_the_published_one()
    {
        var options = new MixtureOptions { UseUniversalGasConstant = true };

        double gasConstant = GergModel.Create(GergEdition.Gerg2008, s_names, s_composition, options)
            .Constant(Property.GasConstant);

        Assert.AreEqual(8.314472, gasConstant, 1e-14);
    }

    [TestMethod]
    [DataRow(Property.TriplePointTemperature)]
    [DataRow(Property.TriplePointPressure)]
    [DataRow(Property.FlammabilityHazard)]
    public void What_the_publication_does_not_contain_is_refused(Property property)
    {
        var mixture = GergModel.Create(GergEdition.Gerg2008, s_names, s_composition);
        var pure = PureGergModel.Create(GergEdition.Gerg2008, "methane");

        Assert.ThrowsException<PropertyNotAvailableException>(() => mixture.Constant(property));
        Assert.ThrowsException<PropertyNotAvailableException>(() => pure.Constant(property));
    }

    [TestMethod]
    public void A_single_component_is_a_pure_fluid_with_a_boiling_point()
    {
        var methane = PureGergModel.Create(GergEdition.Gerg2008, "Methane");

        PureFluidState liquid = methane.StateAt(Property.Temperature, 150, Property.MolarQuality, 0);
        PureFluidState vapour = methane.StateAt(Property.Temperature, 150, Property.MolarQuality, 1);

        // The accurate equation of the same fluid is close, and the phases are in equilibrium.
        double accurate = Fluid.LoadPure("Methane").StateAt(Property.Temperature, 150, Property.MolarQuality, 0).Pressure;
        AssertRelative(accurate, liquid.Pressure, 1e-3);
        AssertRelative(liquid.Fugacity, vapour.Fugacity, 1e-9);
        Assert.AreEqual("methane", methane.Name);
        Assert.ThrowsException<OutOfRangeException>(
            () => methane.StateAt(Property.Temperature, 701, Property.Pressure, 1e5));
    }

    [TestMethod]
    [DataRow(Phase.Gas, 200.0, 2e6)]
    [DataRow(Phase.Liquid, 120.0, 2e6)]
    public void A_mixture_of_one_component_is_the_pure_fluid(Phase phase, double temperature, double pressure)
    {
        PureFluidState pure = PureGergModel.Create(GergEdition.Gerg2008, "methane")
            .StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
        MixtureState mixture = GergModel.Create(GergEdition.Gerg2008, ["methane"], new Composition(1))
            .StateAt(Property.Temperature, temperature, Property.Pressure, pressure, phase);

        AssertRelative(pure.MolarDensity, mixture.MolarDensity, 1e-10);
        AssertRelative(pure[Property.MolarEnthalpy], mixture[Property.MolarEnthalpy], 1e-10);
        AssertRelative(pure.Fugacity, mixture.FugacityOf(0), 1e-10);
    }

    private static void AssertRelative(double expected, double actual, double tolerance) =>
        Assert.AreEqual(expected, actual, tolerance * Math.Abs(expected));
}
