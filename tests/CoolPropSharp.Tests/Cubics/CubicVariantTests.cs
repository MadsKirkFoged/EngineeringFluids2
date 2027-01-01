using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Cubics;

/// <summary>
/// Tests ordinary fluids whose residual part is a cubic equation, such as "Propane-SRK". The recorded values are those of
/// <c>PropsSI</c> in CoolProp 8.1.0.
/// </summary>
[TestClass]
public sealed class CubicVariantTests
{
    [TestMethod]
    [DataRow("D", 300, 1e5, "Propane-SRK", 1.7951213674820565)]
    [DataRow("D", 300, 1e5, "74-98-6-SRK", 1.7951213674820565)]
    [DataRow("D", 300, 2e8, "Propane-SRK", 624.8447003555051)]
    [DataRow("D", 300, 5e6, "HEOS::Propane-PengRobinson", 527.7785847757921)]
    [DataRow("H", 300, 5e6, "Propane-PengRobinson", 270881.7876198847)]
    [DataRow("C", 300, 1e5, "Propane-PengRobinson", 1683.651983493072)]
    [DataRow("V", 300, 1e5, "Propane-PengRobinson", 8.195945384584734e-6)]
    [DataRow("L", 300, 1e5, "Propane-PengRobinson", 0.018513187853235077)]
    [DataRow("D", 300, 1e5, "Water-PengRobinson", 847.6089491619225)]
    [DataRow("D", 300, 1e5, "Methane-SRK[0.5]&Ethane[0.5]", 0.9281050252166547)]
    [DataRow("D", 300, 5e6, "Methane-PengRobinson[0.5]&Ethane-PengRobinson[0.5]", 61.5105757535566)]
    public void Single_phases_are_those_of_the_original(
        string output, double temperature, double pressure, string fluid, double expected) =>
        Close.AssertAreClose(expected, CoolProp.PropsSI(output, "T", temperature, "P", pressure, fluid), 1e-12);

    [TestMethod]
    [DataRow("P", 0, 2696029.128783829)]
    [DataRow("P", 1, 442075.0604067666)]
    [DataRow("D", 0, 455.63379275762696)]
    public void Boiling_mixtures_are_those_of_the_original(string output, double quality, double expected) =>
        Close.AssertAreClose(
            expected,
            CoolProp.PropsSI(output, "T", 200, "Q", quality, "Methane-PengRobinson[0.5]&Ethane-PengRobinson[0.5]"),
            1e-11);

    /// <summary>
    /// Such a liquid is almost as dense as closest packing. The mixture would form more than two phases there, so the phase
    /// must be imposed.
    /// </summary>
    [TestMethod]
    public void A_liquid_far_below_its_freezing_point_has_the_density_of_the_original() => Close.AssertAreClose(
        7983.329900003967,
        CoolProp.PropsSI(
            "Dmolar", "T|liquid", 76.93, "P", 11147, "n-Decane-PengRobinson[0.609295]&Methane-PengRobinson[0.390705]"),
        1e-9);

    /// <summary>
    /// The original takes the vapour pressure of the accurate equation instead, so that liquid and vapour are not in
    /// equilibrium: see 09-2.10 in docs/DIFFERENCES.md.
    /// </summary>
    [TestMethod]
    [DataRow("Propane", 120)]
    [DataRow("Propane", 300)]
    [DataRow("Propane", 369.8)]
    [DataRow("Water", 300)]
    [DataRow("CarbonDioxide", 230)]
    [DataRow("R1234yf", 350)]
    [DataRow("Decane", 280)]
    public void Boiling_liquid_and_vapour_are_in_equilibrium(string name, double temperature)
    {
        foreach (string ending in new[] { "-SRK", "-PengRobinson" })
        {
            FluidModel fluid = Fluid.Load(name + ending);
            FluidState liquid = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);
            FluidState vapour = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1);
            double thermalEnergy = fluid.Constant(Property.GasConstant) * temperature;

            Assert.AreEqual(
                0,
                (liquid[Property.MolarGibbsEnergy] - vapour[Property.MolarGibbsEnergy]) / thermalEnergy,
                1e-8,
                fluid.Name);
            Assert.AreEqual(liquid.Pressure, vapour.Pressure);
        }
    }

    [TestMethod]
    public void Every_fluid_boils_in_the_whole_range()
    {
        foreach (string name in Fluid.Names.Where(name => Fluid.LoadPure(name).Description.IsPure))
        {
            foreach (string ending in new[] { "-SRK", "-PengRobinson" })
            {
                FluidModel fluid = Fluid.Load(name + ending);
                double lowest = fluid.Constant(Property.TriplePointTemperature);
                double critical = fluid.Constant(Property.CriticalTemperature);
                foreach (double part in new[] { 0.01, 0.3, 0.7, 0.95, 0.999 })
                {
                    double temperature = lowest + part * (critical - lowest);
                    FluidState boiling = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);
                    double again = fluid
                        .StateAt(Property.Pressure, boiling.Pressure, Property.MolarQuality, 1).Temperature;
                    Close.AssertAreClose(temperature, again, 1e-8, fluid.Name);
                }
            }
        }
    }

    /// <summary>
    /// A blend with such a name keeps the bubble and the dew line of its accurate equation, as in the original. A quality
    /// between them is refused at a given temperature.
    /// </summary>
    [TestMethod]
    [DataRow("Air-SRK", 118.055, 0, 1953403.8862216435, 21080.223846600045)]
    [DataRow("Air-SRK", 118.055, 1, 1806752.5387661306, 2599.867560708275)]
    [DataRow("R410A-PengRobinson", 340.159, 0, 4470743.900325346, 7784.728953914884)]
    [DataRow("R410A-PengRobinson", 340.159, 1, 4465655.901667742, 3582.4813983906743)]
    public void A_named_blend_boils_as_in_the_original(
        string fluid, double temperature, double quality, double pressure, double density)
    {
        FluidState state = Fluid.Load(fluid).StateAt(Property.Temperature, temperature, Property.MolarQuality, quality);

        Close.AssertAreClose(pressure, state.Pressure, 1e-9);
        Close.AssertAreClose(density, state.MolarDensity, 1e-9);
        Assert.ThrowsException<UnsupportedInputException>(
            () => Fluid.Load(fluid).StateAt(Property.Temperature, temperature, Property.MolarQuality, 0.4));
    }

    [TestMethod]
    [DataRow(0, 116.48313693084143)]
    [DataRow(0.4, 117.08454751527128)]
    [DataRow(1, 117.9866633919161)]
    public void A_named_blend_boils_over_a_range_of_temperatures(double quality, double expected) => Close.AssertAreClose(
        expected, CoolProp.PropsSI("T", "P", 1.8e6, "Q", quality, "Air-SRK"), 1e-9);

    /// <summary>
    /// The curve of the accurate equation is too dense for the liquid of SRK by more than 10 %. Once, this liquid was taken for a
    /// meaningless solution, and a wrong density was returned. The first three densities are those of the original.
    /// </summary>
    [TestMethod]
    [DataRow("R404A-SRK", Property.Pressure, 22649, Property.MolarQuality, 0, 12403.521396256789)]
    [DataRow("R410A-SRK", Property.Pressure, 29000, Property.MolarQuality, 0, 16309.361678786892)]
    [DataRow("R404A-SRK", Property.Temperature, 199.999, Property.Pressure, 1e5, 12405.46640179781)]
    [DataRow("R404A-SRK", Property.Temperature, 200, Property.MolarEnthalpy, 14000, 72.288224841184)]
    [DataRow("R404A-SRK", Property.MolarEnthalpy, 32051.431260756755, Property.MolarEntropy, 157.96068787094646, 41.128245392)]
    [DataRow("R410A-SRK", Property.MolarDensity, 32.97177247742511, Property.MolarEnthalpy, 25932.853304226042, 32.971772477425)]
    public void The_cold_liquid_of_a_named_blend_is_found(
        string fluid, Property first, double firstValue, Property second, double secondValue, double density)
    {
        FluidState state = Fluid.Load(fluid).StateAt(first, firstValue, second, secondValue);

        Close.AssertAreClose(density, state.MolarDensity, 1e-9);
    }

    [TestMethod]
    [DataRow("R404A-SRK")]
    [DataRow("R407C-SRK")]
    [DataRow("R410A-SRK")]
    [DataRow("R507A-SRK")]
    public void Every_pair_leads_back_to_a_cold_mixture_of_a_named_blend(string name)
    {
        FluidModel fluid = Fluid.Load(name);
        FluidState mixture = fluid.StateAt(Property.Pressure, 1e5, Property.MolarQuality, 0.3);
        (Property First, Property Second)[] pairs =
        [
            (Property.Temperature, Property.MolarDensity),
            (Property.Temperature, Property.MolarEnthalpy),
            (Property.Pressure, Property.MolarEntropy),
            (Property.MolarDensity, Property.MolarEnthalpy),
            (Property.MolarDensity, Property.MolarEntropy),
            (Property.MolarDensity, Property.MolarInternalEnergy),
            (Property.MolarEnthalpy, Property.MolarEntropy),
        ];

        foreach ((Property first, Property second) in pairs)
        {
            FluidState state = fluid.StateAt(first, mixture[first], second, mixture[second]);

            Close.AssertAreClose(mixture.Temperature, state.Temperature, 1e-9, $"{first}, {second}");
            Close.AssertAreClose(mixture.MolarDensity, state.MolarDensity, 1e-8, $"{first}, {second}");
        }
    }

    /// <summary>
    /// The molecules fill all of the space at a density of 1/b. The original returns -390 MPa for 20000 mol/m³ of propane,
    /// and 1.5e24 Pa for the mixture.
    /// </summary>
    [TestMethod]
    [DataRow("Propane-SRK", 20000)]
    [DataRow("Propane-SRK", 1e6)]
    [DataRow("Methane[0.5]&Ethane-SRK[0.5]", 1e6)]
    public void A_density_beyond_closest_packing_is_refused(string fluid, double density)
    {
        FluidModel model = Fluid.Load(fluid);

        var error = Assert.ThrowsException<OutOfRangeException>(
            () => model.StateAt(Property.Temperature, 300, Property.MolarDensity, density, Phase.Gas));

        StringAssert.Contains(error.Message, "too high");
    }

    [TestMethod]
    [DataRow("Propane-srk")]
    [DataRow("NoSuchFluid-SRK")]
    [DataRow("-SRK")]
    [DataRow("PR::Propane-SRK")]
    public void Other_names_are_refused(string fluid) =>
        Assert.ThrowsException<UnknownFluidException>(() => CoolProp.PropsSI("D", "T", 300, "P", 1e5, fluid));
}
