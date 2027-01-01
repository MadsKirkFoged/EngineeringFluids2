using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>Checks <see cref="ExcessProperties"/> with relations that are not used to calculate them.</summary>
[TestClass]
public sealed class ExcessPropertiesTests
{
    private static readonly MixtureModel s_alcohol = Fluid.LoadMixture(["Ethanol", "Water"], new Composition(0.3, 0.7));

    private static readonly MixtureModel s_gas = Fluid.LoadMixture(["Methane", "CarbonDioxide"], new Composition(0.6, 0.4));

    private static readonly MixtureModel s_gergGas =
        GergModel.Create(GergEdition.Gerg2008, ["methane", "carbondioxide"], new Composition(0.6, 0.4));

    private static readonly MixtureModel s_cubicGas = CubicModel.Create(
        CubicEquation.PengRobinson, ["Methane", "CarbonDioxide"], new Composition(0.6, 0.4));

    private static readonly MixtureModel s_ammonia = AmmoniaWaterModel.Create(0.4);

    public static IEnumerable<object[]> States =>
    [
        [s_alcohol, 320.0, 1e6],
        [s_gas, 300.0, 5e6],
        [s_gas, 350.0, 2e7],
        [s_gergGas, 300.0, 5e6],
        [s_gergGas, 350.0, 2e7],
        [s_cubicGas, 300.0, 5e6],
        [s_cubicGas, 350.0, 2e7],
        [s_ammonia, 300.0, 5e6],
        [s_ammonia, 420.0, 2e7],
    ];

    public static IEnumerable<object[]> StatesWithOneGasConstant => States.Where(state => state[0] is not MultiFluidModel);

    /// <summary>
    /// The mixture has another gas constant than each of its components, up to 6e-5 times. As in the original, this remains
    /// in the difference and limits the agreement.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(States))]
    public void Volume_and_entropy_are_slopes_of_the_Gibbs_energy(MixtureModel model, double temperature, double pressure)
    {
        ExcessProperties excess = ExcessAt(model, temperature, pressure);
        double pressureStep = 1e-4 * pressure;
        double temperatureStep = 1e-4 * temperature;

        double perPressure = (ExcessAt(model, temperature, pressure + pressureStep).MolarGibbsEnergy
            - ExcessAt(model, temperature, pressure - pressureStep).MolarGibbsEnergy) / (2 * pressureStep);
        double perTemperature = (ExcessAt(model, temperature + temperatureStep, pressure).MolarGibbsEnergy
            - ExcessAt(model, temperature - temperatureStep, pressure).MolarGibbsEnergy) / (2 * temperatureStep);

        Close.AssertAreClose(excess.MolarVolume, perPressure, 1e-3);
        Close.AssertAreClose(-excess.MolarEntropy, perTemperature, 1e-3);
    }

    /// <summary>
    /// g_ex/(R·T) = sum x_i·ln(phi_i / phi_i,pure). Fugacity coefficients come from derivatives by amounts. In these models the
    /// mixture and its pure components have exactly the same gas constant, so it does not limit the agreement.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(StatesWithOneGasConstant))]
    public void The_Gibbs_energy_agrees_with_fugacity_coefficients(MixtureModel model, double temperature, double pressure)
    {
        MixtureState state = StateOf(model, temperature, pressure);

        double expected = model.Composition.Average(i => Math.Log(
            state.FugacityCoefficientOf(i)
            / StateOf(model.WithComposition(OnlyComponent(i)), temperature, pressure).FugacityCoefficientOf(i)));

        double thermalEnergy = model.Constant(Property.GasConstant) * temperature;
        Close.AssertAreClose(expected, state.CalculateExcessProperties().MolarGibbsEnergy / thermalEnergy, 1e-9);
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void The_energies_belong_together(MixtureModel model, double temperature, double pressure)
    {
        ExcessProperties excess = ExcessAt(model, temperature, pressure);

        Assert.AreEqual(
            excess.MolarInternalEnergy + pressure * excess.MolarVolume, excess.MolarEnthalpy, 1e-6);
        Assert.AreEqual(excess.MolarEnthalpy - temperature * excess.MolarEntropy, excess.MolarGibbsEnergy, 1e-6);
        Assert.AreEqual(excess.MolarGibbsEnergy - pressure * excess.MolarVolume, excess.MolarHelmholtzEnergy, 1e-6);
    }

    /// <summary>A well-known effect: a litre of each gives less than two litres.</summary>
    [TestMethod]
    public void Ethanol_and_water_shrink_when_mixed() =>
        Assert.IsTrue(ExcessAt(s_alcohol, 298.15, 1e5).MolarVolume < 0);

    [TestMethod]
    public void Values_per_kilogram_are_those_per_mole_divided_by_the_molar_mass()
    {
        ExcessProperties excess = ExcessAt(s_gas, 300, 5e6);
        double mass = s_gas.MolarMass;

        Assert.AreEqual(excess.MolarVolume / mass, excess.MassVolume);
        Assert.AreEqual(excess.MolarEnthalpy / mass, excess.MassEnthalpy);
        Assert.AreEqual(excess.MolarInternalEnergy / mass, excess.MassInternalEnergy);
        Assert.AreEqual(excess.MolarEntropy / mass, excess.MassEntropy);
        Assert.AreEqual(excess.MolarGibbsEnergy / mass, excess.MassGibbsEnergy);
        Assert.AreEqual(excess.MolarHelmholtzEnergy / mass, excess.MassHelmholtzEnergy);
    }

    /// <summary>The original returns NaN, because it multiplies 0 by ln 0.</summary>
    [TestMethod]
    public void An_absent_component_changes_nothing()
    {
        MixtureModel three = Fluid.LoadMixture(["Methane", "Water", "CarbonDioxide"], new Composition(0.6, 0, 0.4));

        ExcessProperties expected = ExcessAt(s_gas, 300, 5e6);
        ExcessProperties found = ExcessAt(three, 300, 5e6);

        Close.AssertAreClose(expected.MolarGibbsEnergy, found.MolarGibbsEnergy, 1e-9);
        Close.AssertAreClose(expected.MolarEntropy, found.MolarEntropy, 1e-9);
    }

    [TestMethod]
    public void A_single_component_has_no_excess_properties()
    {
        ExcessProperties excess = ExcessAt(s_cubicGas.WithComposition(OnlyComponent(0)), 300, 5e6);

        Assert.AreEqual(0, excess.MolarVolume);
        Assert.AreEqual(0, excess.MolarEntropy);
        Assert.AreEqual(0, excess.MolarGibbsEnergy);
    }

    [TestMethod]
    public void A_solid_component_is_an_error() =>
        Assert.ThrowsException<OutOfRangeException>(() => ExcessAt(
            Fluid.LoadMixture(["Methane", "Water"], new Composition(0.99, 0.01)), 250, 1e5));

    /// <summary>The mixture itself has a state, so the message must name the component that has none.</summary>
    [TestMethod]
    public void An_error_names_the_component()
    {
        MixtureModel gas = Fluid.LoadMixture(["Methane", "n-Butane"], new Composition(0.5, 0.5));
        MixtureModel moist = Fluid.LoadMixture(["Methane", "Water"], new Composition(0.99, 0.01));

        var boils = Assert.ThrowsException<AmbiguousStateException>(() => ExcessAt(gas, 300, 257596.134));
        var freezes = Assert.ThrowsException<OutOfRangeException>(() => ExcessAt(moist, 250, 1e5));

        StringAssert.Contains(boils.Message, "pure component n-Butane boils");
        StringAssert.Contains(freezes.Message, "pure component Water does not exist");
        StringAssert.Contains(freezes.Message, "freeze");
    }

    [TestMethod]
    public void A_stretched_liquid_has_none()
    {
        MixtureState stretched = Fluid.LoadMixture(["Methane", "Ethane"], new Composition(0.5, 0.5))
            .StateAt(Property.Temperature, 150, Property.MolarDensity, 18000, Phase.Liquid);

        Assert.IsTrue(stretched.Pressure < 0);
        var error = Assert.ThrowsException<OutOfRangeException>(stretched.CalculateExcessProperties);
        StringAssert.Contains(error.Message, "no excess properties");
    }

    /// <summary>
    /// The excess volume of a thin gas depends on second virial coefficients only, so the pressure has no influence. With the
    /// different gas constants of the original this is not visible at low pressure.
    /// </summary>
    [TestMethod]
    [DataRow("Nitrogen", "Oxygen", -0.1714e-6)]
    [DataRow("Nitrogen", "Argon", -0.0791e-6)]
    public void With_one_gas_constant_a_thin_gas_has_a_constant_excess_volume(string first, string second, double expected)
    {
        MixtureModel gas = Fluid.LoadMixture(
            [first, second], new Composition(0.5, 0.5), new MixtureOptions { UseUniversalGasConstant = false });

        Close.AssertAreClose(expected, ExcessAt(gas, 300, 1e3).MolarVolume, 1e-3);
        Close.AssertAreClose(expected, ExcessAt(gas, 300, 1e4).MolarVolume, 1e-3);
    }

    [TestMethod]
    public void Pc_saft_has_none() => Assert.ThrowsException<PropertyNotAvailableException>(() => ExcessAt(
        (MixtureModel)Fluid.Load("PCSAFT::METHANE[0.4]&N-HEXANE[0.6]"), 300, 1e5));

    private static Composition OnlyComponent(int component) => component == 0 ? new Composition(1, 0) : new Composition(0, 1);

    private static ExcessProperties ExcessAt(MixtureModel model, double temperature, double pressure) =>
        StateOf(model, temperature, pressure).CalculateExcessProperties();

    private static MixtureState StateOf(MixtureModel model, double temperature, double pressure) =>
        model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
}
