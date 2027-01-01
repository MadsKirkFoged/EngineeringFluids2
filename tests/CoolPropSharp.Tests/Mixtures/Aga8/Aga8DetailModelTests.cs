using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Aga8;

[TestClass]
public class Aga8DetailModelTests
{
    private static readonly string[] s_names = ["methane", "ethane", "propane", "n-butane", "nitrogen", "carbondioxide"];
    private static readonly Composition s_composition = new(0.92, 0.04, 0.01, 0.005, 0.015, 0.01);

    /// <summary>The publication states 0.1 %, and GERG-2008 as well.</summary>
    [TestMethod]
    [DataRow(270)]
    [DataRow(300)]
    [DataRow(335)]
    public void The_density_of_a_pipeline_gas_agrees_with_GERG_2008(double temperature)
    {
        var detail = Aga8DetailModel.Create(s_names, s_composition);
        var gerg = GergModel.Create(GergEdition.Gerg2008, s_names, s_composition);
        foreach (double pressure in new[] { 1e5, 2e6, 5e6, 1e7 })
        {
            double density = detail.StateAt(Property.Temperature, temperature, Property.Pressure, pressure).MolarDensity;
            double expected = gerg.StateAt(Property.Temperature, temperature, Property.Pressure, pressure).MolarDensity;

            Assert.AreEqual(expected, density, 0.0006 * expected);
        }
    }

    /// <summary>Both have the same zero: the ideal gas at 25 °C and 101325 Pa.</summary>
    [TestMethod]
    public void Enthalpy_and_entropy_have_the_same_zero_as_in_GERG_2008()
    {
        MixtureState detail = Aga8DetailModel.Create(s_names, s_composition)
            .StateAt(Property.Temperature, 320, Property.Pressure, 3e6);
        MixtureState gerg = GergModel.Create(GergEdition.Gerg2008, s_names, s_composition)
            .StateAt(Property.Temperature, 320, Property.Pressure, 3e6);

        Assert.AreEqual(gerg[Property.MolarEnthalpy], detail[Property.MolarEnthalpy], 2);
        Assert.AreEqual(gerg[Property.MolarEntropy], detail[Property.MolarEntropy], 0.01);
    }

    [TestMethod]
    [DataRow(Property.Pressure, Property.MolarEnthalpy)]
    [DataRow(Property.Pressure, Property.MolarEntropy)]
    [DataRow(Property.Temperature, Property.MolarDensity)]
    [DataRow(Property.MolarDensity, Property.Pressure)]
    [DataRow(Property.MassEnthalpy, Property.MassEntropy)]
    public void Other_inputs_lead_to_the_same_state(Property first, Property second)
    {
        var gas = Aga8DetailModel.Create(s_names, s_composition);
        MixtureState expected = gas.StateAt(Property.Temperature, 310, Property.Pressure, 6e6);

        MixtureState state = gas.StateAt(first, expected[first], second, expected[second]);

        Assert.AreEqual(310, state.Temperature, 1e-6);
        Assert.AreEqual(expected.MolarDensity, state.MolarDensity, 1e-6 * expected.MolarDensity);
    }

    /// <summary>The chemical potential is the derivative of the Helmholtz energy by the amount, at constant volume.</summary>
    [TestMethod]
    public void Chemical_potentials_of_all_components_are_derivatives_of_the_Helmholtz_energy()
    {
        const double Temperature = 320;
        var gas = Aga8DetailModel.Create(Aga8DetailModel.AllComponents, Aga8PublishedStateTests.GasWithAllComponents);
        MixtureState state = gas.StateAt(Property.Temperature, Temperature, Property.Pressure, 2e7, Phase.Gas);
        double volume = 1 / state.MolarDensity;

        for (int i = 0; i < gas.Components.Count; i++)
        {
            double step = 1e-4 * gas.Composition[i];
            double expected = (EnergyWithMoreOf(i, step) - EnergyWithMoreOf(i, -step)) / (2 * step);

            Assert.AreEqual(expected, state.ChemicalPotentialOf(i), 1e-4 * Math.Abs(expected), gas.Components[i]);
        }

        double EnergyWithMoreOf(int component, double step)
        {
            double[] amounts = [.. gas.Composition];
            amounts[component] += step;
            double sum = amounts.Sum();
            return sum * gas.WithComposition(Composition.FromAmounts(amounts))
                .StateAt(Property.Temperature, Temperature, Property.MolarDensity, sum / volume, Phase.Gas)[Property.MolarHelmholtzEnergy];
        }
    }

    [TestMethod]
    [DataRow("methane", 150, 5e6)]
    [DataRow("carbondioxide", 290, 7e6)]
    [DataRow("carbondioxide", 290, 2e7)]
    public void A_pure_liquid_is_refused(string name, double temperature, double pressure)
    {
        var fluid = Aga8DetailModel.Create([name], new Composition(1));

        var error = Assert.ThrowsException<OutOfRangeException>(
            () => fluid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure));

        StringAssert.Contains(error.Message, "only for gases");
    }

    [TestMethod]
    [DataRow(150, 5e6, "is a liquid")]
    [DataRow(200, 3e7, "is a liquid")]
    [DataRow(200, 3e6, "consists of liquid and vapour")]
    public void A_mixture_that_is_not_a_gas_is_refused(double temperature, double pressure, string reason)
    {
        var fluid = Aga8DetailModel.Create(["methane", "propane"], new Composition(0.8, 0.2));

        var error = Assert.ThrowsException<OutOfRangeException>(
            () => fluid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure));

        StringAssert.Contains(error.Message, reason);
    }

    /// <summary>This gas is denser than its critical point, but warmer.</summary>
    [TestMethod]
    public void A_dense_gas_above_the_critical_temperature_is_accepted()
    {
        var gas = Aga8DetailModel.Create(["methane", "propane"], new Composition(0.8, 0.2));

        MixtureState state = gas.StateAt(Property.Temperature, 330, Property.Pressure, 6e7);

        Assert.IsTrue(state.MolarDensity > gas.Constant(Property.ReducingMolarDensity));
    }

    /// <summary>The critical point of this mixture is far above the pressures of the equation.</summary>
    [TestMethod]
    public void A_dense_gas_with_much_hydrogen_is_accepted()
    {
        var gas = Aga8DetailModel.Create(["methane", "hydrogen"], new Composition(0.5, 0.5));

        Assert.IsTrue(gas.StateAt(Property.Temperature, 300, Property.Pressure, 1e8).MolarDensity > 2e4);
    }

    /// <summary>GERG-2008 finds no critical point for these gases, which is so for many natural gases with traces of water.</summary>
    [TestMethod]
    [DataRow("water", 0.0001, 290, 1.2e7)]
    [DataRow("helium", 0.5, 300, 1.3e8)]
    public void A_dense_gas_without_a_critical_point_is_accepted(
        string second, double fraction, double temperature, double pressure)
    {
        string[] names = ["methane", second];
        var composition = new Composition(1 - fraction, fraction);
        Assert.IsFalse(GergModel.Create(GergEdition.Gerg2008, names, composition).FindCriticalPoints().Any(point => point.IsStable));

        MixtureState state = Aga8DetailModel.Create(names, composition)
            .StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        Assert.AreEqual(Phase.Gas, state.Phase);
    }

    /// <summary>At this temperature and pressure, the equation has a gas with about two thirds of the real density.</summary>
    [TestMethod]
    public void A_density_far_from_that_of_GERG_2008_is_refused()
    {
        string[] names = ["methane", "ethane", "n-octane"];
        var composition = new Composition(0.892, 0.069, 0.039);
        var gas = Aga8DetailModel.Create(names, composition);

        var error = Assert.ThrowsException<OutOfRangeException>(
            () => gas.StateAt(Property.Temperature, 229.5, Property.Pressure, 1.95e7));

        StringAssert.Contains(error.Message, "cannot describe");
        double detail = gas.StateAt(Property.Temperature, 229.5, Property.Pressure, 1.95e7, Phase.Gas).MolarDensity;
        double gerg = GergModel.Create(GergEdition.Gerg2008, names, composition)
            .StateAt(Property.Temperature, 229.5, Property.Pressure, 1.95e7).MolarDensity;
        Assert.IsTrue(detail < 0.7 * gerg);
    }

    /// <summary>
    /// Near the critical point, a change of pressure by less than 1 % changes the density by more than 10 %. So the pressure decides.
    /// The reference equations of the pure fluids show that it is right within this 1 %.
    /// </summary>
    [TestMethod]
    [DataRow("CarbonDioxide", 304.4323282, 10625)]
    [DataRow("Ethane", 305.627322, 7558)]
    public void A_gas_near_its_critical_point_is_accepted(string fluid, double temperature, double density)
    {
        MixtureState state = Aga8DetailModel.Create([fluid], new Composition(1))
            .StateAt(Property.Temperature, temperature, Property.MolarDensity, density);

        double expected = CoolProp.PropsSI("P", "T", temperature, "Dmolar", density, fluid);
        Assert.AreEqual(expected, state.Pressure, 0.01 * expected);
    }

    /// <summary>
    /// GERG-2008 has neither a critical point for this mixture nor a state at a lower density, because water would freeze.
    /// </summary>
    [TestMethod]
    public void Where_nobody_knows_whether_it_is_a_gas_the_phase_must_be_imposed()
    {
        var dense = Aga8DetailModel.Create(["methane", "water"], new Composition(0.9999, 0.0001));

        var error = Assert.ThrowsException<SolutionNotFoundException>(
            () => dense.StateAt(Property.Temperature, 185, Property.Pressure, 1.2e7));

        StringAssert.Contains(error.Message, "impose");
    }

    /// <summary>Between the densities of vapour and liquid, a temperature and a density give a pressure, but no gas.</summary>
    [TestMethod]
    public void A_density_inside_of_the_two_phase_region_is_refused()
    {
        var methane = Aga8DetailModel.Create(["methane"], new Composition(1));

        Assert.ThrowsException<OutOfRangeException>(
            () => methane.StateAt(Property.Temperature, 170, Property.MolarDensity, 8000));
    }

    [TestMethod]
    [DataRow(500, 1e6)]
    [DataRow(140, 1e4)]
    [DataRow(400, 1.5e8)]
    public void Conditions_outside_of_the_range_are_refused_unless_the_limits_are_off(double temperature, double pressure)
    {
        var gas = Aga8DetailModel.Create(["methane"], new Composition(1));
        var unlimited = Aga8DetailModel.Create(
            ["methane"], new Composition(1), new MixtureOptions { CheckLimits = false });

        Assert.ThrowsException<OutOfRangeException>(
            () => gas.StateAt(Property.Temperature, temperature, Property.Pressure, pressure));
        Assert.IsTrue(unlimited.StateAt(Property.Temperature, temperature, Property.Pressure, pressure).MolarDensity > 0);
    }

    /// <summary>GERG-2008, which tells whether there is a gas, has a range of its own. It ends at 700 K.</summary>
    [TestMethod]
    [DataRow(1.0)]
    [DataRow(0.9)]
    public void Without_limits_a_gas_may_be_hotter_than_the_range_of_GERG_2008(double methane)
    {
        var gas = Aga8DetailModel.Create(
            ["methane", "ethane"], new Composition(methane, 1 - methane), new MixtureOptions { CheckLimits = false });

        double density = gas.StateAt(Property.Temperature, 800, Property.Pressure, 1e6).MolarDensity;

        Assert.AreEqual(gas.StateAt(Property.Temperature, 800, Property.Pressure, 1e6, Phase.Gas).MolarDensity, density);
        Assert.AreEqual(1e6 / (8.31451 * 800), density, 0.01 * density);
    }

    [TestMethod]
    public void What_a_gas_does_not_have_is_refused()
    {
        var gas = Aga8DetailModel.Create(s_names, s_composition);

        Assert.ThrowsException<UnsupportedInputException>(
            () => gas.StateAt(Property.Temperature, 200, Property.MolarQuality, 1));
        Assert.ThrowsException<OutOfRangeException>(
            () => gas.StateAt(Property.Temperature, 200, Property.Pressure, 5e6, Phase.Liquid));
        Assert.ThrowsException<PropertyNotAvailableException>(() => gas.Constant(Property.CriticalTemperature));
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => gas.StateAt(Property.Temperature, 300, Property.Pressure, 5e6).Viscosity);
    }

    [TestMethod]
    public void Another_fluid_is_not_a_component()
    {
        var error = Assert.ThrowsException<UnknownFluidException>(
            () => Aga8DetailModel.Create(["methane", "R134a"], new Composition(0.9, 0.1)));

        StringAssert.Contains(error.Message, "not a component");
    }

    [TestMethod]
    public void The_reference_state_can_be_chosen()
    {
        var gas = Aga8DetailModel.Create(s_names, s_composition);
        double density = gas.StateAt(Property.Temperature, 300, Property.Pressure, 1e6).MolarDensity;

        MixtureState state = gas.WithReferenceState(ReferenceState.Custom(300, density, 1000, 10))
            .StateAt(Property.Temperature, 300, Property.Pressure, 1e6);

        Assert.AreEqual(1000, state[Property.MolarEnthalpy], 1e-6);
        Assert.AreEqual(10, state[Property.MolarEntropy], 1e-9);
    }

    [TestMethod]
    public void The_ranges_tell_what_is_wrong()
    {
        var usual = Aga8DetailModel.Create(s_names, s_composition);
        var rich = Aga8DetailModel.Create(["methane", "ethane"], new Composition(0.8, 0.2));

        Assert.AreEqual(0, usual.LimitsExceeded(Aga8Range.PipelineQuality, 300, 1e7).Count);
        Assert.AreEqual(1, usual.LimitsExceeded(Aga8Range.PipelineQuality, 300, 2e7).Count);
        StringAssert.Contains(rich.LimitsExceeded(Aga8Range.PipelineQuality, 300, 1e7).Single(), "20 mol % of ethane");
        Assert.AreEqual(0, rich.LimitsExceeded(Aga8Range.IntermediateQuality, 300, 1e7).Count);
    }

    [TestMethod]
    public void The_uncertainty_grows_with_pressure()
    {
        Assert.AreEqual(0.001, Aga8DetailModel.UncertaintyOfDensity(300, 1e7));
        Assert.AreEqual(0.01, Aga8DetailModel.UncertaintyOfDensity(300, 1.3e8));
        Assert.ThrowsException<OutOfRangeException>(() => Aga8DetailModel.UncertaintyOfDensity(300, 1.5e8));
    }

    [TestMethod]
    public void A_fluid_string_selects_the_equation()
    {
        double density = CoolProp.PropsSI("Dmolar", "T", 300, "P", 5e6, "AGA8DETAIL::Methane[0.9]&Ethane[0.1]");
        double expected = Aga8DetailModel.Create(["methane", "ethane"], new Composition(0.9, 0.1))
            .StateAt(Property.Temperature, 300, Property.Pressure, 5e6).MolarDensity;

        Assert.AreEqual(expected, density);
    }
}
