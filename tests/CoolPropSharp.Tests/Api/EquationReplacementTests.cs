using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

/// <summary>Checks <see cref="EquationReplacement"/>.</summary>
[TestClass]
public sealed class EquationReplacementTests
{
    private static readonly PureFluidModel s_propane = Fluid.LoadPure("Propane");

    /// <summary>The expected values are those of the fluids with these names in CoolProp 8.1.0.</summary>
    [TestMethod]
    [DataRow(GeneralisedEquation.SoaveRedlichKwong, 1e5, 1.7951213674820565)]
    [DataRow(GeneralisedEquation.SoaveRedlichKwong, 2e8, 624.8447003555051)]
    [DataRow(GeneralisedEquation.PengRobinson, 5e6, 527.7785847757921)]
    public void Cubic_equations_give_the_values_of_the_original(
        GeneralisedEquation equation, double pressure, double expected) =>
        Close.AssertAreClose(
            expected,
            s_propane.WithEquation(equation).StateAt(Property.Temperature, 300, Property.Pressure, pressure).MassDensity,
            1e-12);

    [TestMethod]
    public void One_component_of_a_mixture_can_be_replaced()
    {
        MultiFluidModel mixture = MultiFluidModel.Create(["Methane", "Ethane"], new Composition(0.5, 0.5));

        MultiFluidModel changed = mixture.WithEquation(0, GeneralisedEquation.SoaveRedlichKwong);

        // This is "Methane-SRK[0.5]&Ethane[0.5]" in CoolProp 8.1.0.
        Close.AssertAreClose(0.9281050252166547, DensityOf(changed), 1e-12);
        Assert.AreEqual(DensityOf(MultiFluidModel.Create(["Methane", "Ethane"], new Composition(0.5, 0.5))), DensityOf(mixture));
        CollectionAssert.AreEqual(new[] { "Methane-SRK", "Ethane" }, changed.Components.ToArray());

        static double DensityOf(MultiFluidModel model) =>
            model.StateAt(Property.Temperature, 300, Property.Pressure, 1e5).MassDensity;
    }

    [TestMethod]
    public void The_excess_properties_belong_to_the_new_equation()
    {
        MultiFluidModel mixture = MultiFluidModel.Create(["Methane", "Ethane"], new Composition(0.5, 0.5))
            .WithEquation(0, GeneralisedEquation.SoaveRedlichKwong);
        MixtureState state = mixture.StateAt(Property.Temperature, 300, Property.Pressure, 5e6);
        double VolumeOf(string fluid) =>
            1 / Fluid.Load(fluid).StateAt(Property.Temperature, 300, Property.Pressure, 5e6).MolarDensity;

        double expected = 1 / state.MolarDensity - (VolumeOf("Methane-SRK") + VolumeOf("Ethane")) / 2;

        Close.AssertAreClose(expected, state.CalculateExcessProperties().MolarVolume, 1e-9);
    }

    [TestMethod]
    public void The_reference_state_is_kept()
    {
        double Change(PureFluidModel model) => EnthalpyOf(model.WithEquation(GeneralisedEquation.PengRobinson))
            - EnthalpyOf(s_propane.WithEquation(GeneralisedEquation.PengRobinson));
        PureFluidModel other = s_propane.WithReferenceState(ReferenceState.Ashrae);

        Assert.AreEqual(EnthalpyOf(other) - EnthalpyOf(s_propane), Change(other), 1e-6);

        static double EnthalpyOf(PureFluidModel model) =>
            model.StateAt(Property.Temperature, 300, Property.Pressure, 1e5)[Property.MolarEnthalpy];
    }

    [TestMethod]
    public void An_equation_can_be_replaced_twice()
    {
        PureFluidModel once = s_propane.WithEquation(GeneralisedEquation.PengRobinson);

        PureFluidModel twice = s_propane.WithEquation(GeneralisedEquation.SoaveRedlichKwong)
            .WithEquation(GeneralisedEquation.PengRobinson);

        Assert.AreEqual("n-Propane-PengRobinson", twice.Name);
        Assert.AreEqual(
            once.StateAt(Property.Temperature, 300, Property.MolarQuality, 0).Pressure,
            twice.StateAt(Property.Temperature, 300, Property.MolarQuality, 0).Pressure);
    }

    /// <summary>
    /// The second replacement starts from the original fluid. The lowest temperature of the first one, its critical point and the
    /// kind of its saturation curve do not remain.
    /// </summary>
    [TestMethod]
    [DataRow("MethylLinolenate", GeneralisedEquation.SoaveRedlichKwong, GeneralisedEquation.XiangDeiters)]
    [DataRow("Air", GeneralisedEquation.XiangDeiters, GeneralisedEquation.SoaveRedlichKwong)]
    [DataRow("n-Dodecane", GeneralisedEquation.XiangDeiters, GeneralisedEquation.PengRobinson)]
    public void The_first_replacement_leaves_no_trace(string name, GeneralisedEquation first, GeneralisedEquation second)
    {
        PureFluidModel fluid = Fluid.LoadPure(name).WithReferenceState(ReferenceState.NormalBoilingPoint);
        PureFluidModel once = fluid.WithEquation(second);
        PureFluidModel twice = fluid.WithEquation(first).WithEquation(second);
        double temperature = 0.8 * once.Constant(Property.CriticalTemperature);

        Property[] constants =
        [
            Property.CriticalTemperature, Property.CriticalPressure, Property.CriticalMolarDensity,
            Property.TriplePointTemperature, Property.TriplePointPressure,
        ];
        foreach (Property constant in constants)
        {
            Assert.AreEqual(once.Constant(constant), twice.Constant(constant), constant.ToString());
        }

        FluidState expected = once.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0.4);
        FluidState found = twice.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0.4);
        Assert.AreEqual(expected.Pressure, found.Pressure);
        Assert.AreEqual(expected[Property.MolarEnthalpy], found[Property.MolarEnthalpy]);
    }

    /// <summary>The new equation is that of one fluid, so a blend boils at one pressure with it.</summary>
    [TestMethod]
    [DataRow("Air", GeneralisedEquation.SoaveRedlichKwong)]
    [DataRow("R410A", GeneralisedEquation.PengRobinson)]
    [DataRow("R407C", GeneralisedEquation.XiangDeiters)]
    public void A_blend_boils_like_a_pure_fluid(string name, GeneralisedEquation equation)
    {
        PureFluidModel blend = Fluid.LoadPure(name).WithEquation(equation);
        double temperature = 0.9 * blend.Constant(Property.CriticalTemperature);

        FluidState half = blend.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0.4);

        AssertIsStable(blend, temperature);
        Assert.AreEqual(blend.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1).Pressure, half.Pressure);
    }

    /// <summary>
    /// The search for the temperature begins at a high density, and there a cubic equation has no meaning.
    /// </summary>
    [TestMethod]
    [DataRow("Water", GeneralisedEquation.SoaveRedlichKwong, 1300, 1e5)]
    [DataRow("Water", GeneralisedEquation.PengRobinson, 1300, 1e5)]
    [DataRow("CarbonDioxide", GeneralisedEquation.SoaveRedlichKwong, 1500, 1e4)]
    [DataRow("1-Butene", GeneralisedEquation.PengRobinson, 101.5, 76.9)]
    [DataRow("D5", GeneralisedEquation.PengRobinson, 238.6, 20.7)]
    public void Energies_lead_back_to_the_state(
        string name, GeneralisedEquation equation, double temperature, double pressure)
    {
        PureFluidModel fluid = Fluid.LoadPure(name).WithEquation(equation);
        FluidState state = fluid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        AssertFinds(Property.Pressure, Property.MolarEnthalpy);
        AssertFinds(Property.Pressure, Property.MolarEntropy);
        AssertFinds(Property.Pressure, Property.MolarInternalEnergy);
        AssertFinds(Property.MolarEnthalpy, Property.MolarEntropy);

        void AssertFinds(Property first, Property second) => Close.AssertAreClose(
            temperature, fluid.StateAt(first, state[first], second, state[second]).Temperature, 1e-7);
    }

    /// <summary>
    /// The equation was made for such fluids. Its authors aim at errors of a few percent, much less than those of a cubic
    /// equation for the density of the liquid.
    /// </summary>
    [TestMethod]
    [DataRow("Methane", 150)]
    [DataRow("Propane", 300)]
    [DataRow("Argon", 110)]
    [DataRow("n-Hexane", 400)]
    [DataRow("CarbonDioxide", 250)]
    public void Xiang_and_Deiters_are_close_to_the_accurate_equation(string name, double temperature)
    {
        PureFluidModel accurate = Fluid.LoadPure(name);
        PureFluidModel simple = accurate.WithEquation(GeneralisedEquation.XiangDeiters);

        FluidState expected = accurate.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);
        FluidState found = simple.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);

        Close.AssertAreClose(expected.MolarDensity, found.MolarDensity, 0.03);
        Close.AssertAreClose(expected.Pressure, found.Pressure, 0.03);
    }

    [TestMethod]
    public void Every_fluid_boils_with_the_equation_of_Xiang_and_Deiters() => CheckAllFluids(fluid =>
    {
        double lowest = fluid.Constant(Property.TriplePointTemperature);
        double critical = fluid.Constant(Property.CriticalTemperature);
        foreach (double part in new[] { 0, 0.01, 0.1, 0.3, 0.5, 0.7, 0.9, 0.98 })
        {
            CheckBoiling(fluid, lowest + part * (critical - lowest));
        }
    });

    /// <summary>
    /// For many fluids with an acentric factor above about 0.35 the equation has two transitions here. Then three densities have
    /// the same pressure and nearly the same Gibbs energy, and only two of them belong to the stable liquid and vapour.
    /// </summary>
    [TestMethod]
    public void The_stable_phases_are_found_close_to_the_critical_point_of_Xiang_and_Deiters() => CheckAllFluids(fluid =>
    {
        double critical = fluid.Constant(Property.CriticalTemperature);
        foreach (double part in new[] { 0.99, 0.992, 0.994, 0.995, 0.996, 0.997, 0.998, 0.999, 0.9995, 0.9999 })
        {
            CheckBoiling(fluid, part * critical);
            AssertIsStable(fluid, part * critical);
        }
    });

    /// <summary>Temperatures at which one of the two transitions was missed or taken for the other.</summary>
    [TestMethod]
    [DataRow("MM", 517.5917495790121)]
    [DataRow("MM", 517.4832073388594)]
    [DataRow("R227EA", 374.4029861406468)]
    [DataRow("n-Perfluoropentane", 419.98941098786645)]
    [DataRow("R236EA", 411.9781221019295)]
    public void Two_transitions_are_told_apart(string name, double temperature)
    {
        PureFluidModel fluid = Fluid.LoadPure(name).WithEquation(GeneralisedEquation.XiangDeiters);

        CheckBoiling(fluid, temperature);
        AssertIsStable(fluid, temperature);
    }

    private static void CheckAllFluids(Action<PureFluidModel> check)
    {
        var problems = new List<string>();
        Parallel.ForEach(Fluid.Names, new ParallelOptions { MaxDegreeOfParallelism = 4 }, name =>
        {
            try
            {
                check(Fluid.LoadPure(name).WithEquation(GeneralisedEquation.XiangDeiters));
            }
            catch (Exception problem) when (problem is FluidPropertyException or UnitTestAssertException)
            {
                lock (problems)
                {
                    problems.Add($"{name}: {problem.Message}");
                }
            }
        });

        Assert.AreEqual(0, problems.Count, string.Join('\n', problems.Order()));
    }

    [TestMethod]
    public void A_component_that_does_not_exist_is_an_error() =>
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => MultiFluidModel
            .Create(["Methane", "Ethane"], new Composition(0.5, 0.5))
            .WithEquation(2, GeneralisedEquation.PengRobinson));

    private static void CheckBoiling(PureFluidModel fluid, double temperature)
    {
        PureFluidState liquid = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);
        PureFluidState vapour = fluid.StateAt(Property.Pressure, liquid.Pressure, Property.MolarQuality, 1);
        double thermalEnergy = fluid.Constant(Property.GasConstant) * temperature;

        Close.AssertAreClose(temperature, vapour.Temperature, 1e-7, fluid.Name);
        Assert.IsTrue(liquid.MolarDensity > vapour.MolarDensity);
        Assert.AreEqual(
            0,
            (liquid[Property.MolarGibbsEnergy] - vapour[Property.MolarGibbsEnergy]) / thermalEnergy,
            1e-6,
            fluid.Name);
    }

    /// <summary>
    /// No other density may have a lower value of a + p·v than liquid and vapour, for which this is the Gibbs energy.
    /// </summary>
    private static void AssertIsStable(PureFluidModel fluid, double temperature)
    {
        FluidState vapour = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1);
        double thermalEnergy = fluid.Constant(Property.GasConstant) * temperature;
        double expected = vapour[Property.MolarGibbsEnergy];
        double critical = fluid.Constant(Property.CriticalMolarDensity);
        for (double density = 0.05 * critical; density < 2.8 * critical; density *= 1.01)
        {
            FluidState other = fluid.StateAt(
                Property.Temperature, temperature, Property.MolarDensity, density, Phase.Gas);
            double energy = other[Property.MolarHelmholtzEnergy] + vapour.Pressure / density;
            Assert.IsTrue(energy > expected - 1e-8 * thermalEnergy, $"{fluid.Name} at {temperature} K and {density} mol/m³");
        }
    }
}
