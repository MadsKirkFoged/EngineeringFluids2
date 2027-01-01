using CoolPropSharp.Helmholtz;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Proven errors of CoolProp 8.1.0 in the calculation of a property from a known state. docs/DIFFERENCES.md lists them
/// under the same references. Results of the original in the comments were recorded from its DLL.
/// </summary>
[TestClass]
public class CorrectedPropertyDefectTests
{
    [TestMethod]
    public void Defect_01_B_2_an_unknown_ozone_depletion_potential_is_not_a_number()
    {
        // The original returns 99999999 for R1233zd(E), although R11 with its large potential has 1 by definition.
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => Fluid.LoadPure("R1233zd(E)").Constant(Property.OzoneDepletionPotential));
        Assert.AreEqual(1, Fluid.LoadPure("R11").Constant(Property.OzoneDepletionPotential));
    }

    [TestMethod]
    [DataRow("Water", 600)]
    [DataRow("n-Propane", 300)]
    [DataRow("CarbonDioxide", 250)]
    public void Defect_02_7_3_the_third_virial_coefficient_is_exact(string fluid, double temperature)
    {
        // p / (rho·R·T) = 1 + B·rho + C·rho² + ..., so C is the slope of (Z - 1) / rho at zero density. The original
        // has only three to six correct digits.
        PureFluidModel model = Fluid.LoadPure(fluid);
        PureFluidState state = model.StateAt(T, temperature, P, 1);

        EquationOfState equation = model.Equations.Equation;
        double Apparent(double density) => equation.ResidualAt(temperature, density).Delta / density;
        double step = 1e-7 * equation.ReducingDensity;
        double expected = (4 * Apparent(2 * step) - Apparent(3 * step) - 3 * Apparent(step)) / (2 * step);

        AssertAreClose(expected, state[Property.ThirdVirialCoefficient], 1e-5);
    }

    [TestMethod]
    public void Defect_02_7_4_the_compressibility_factor_of_a_cold_liquid_fits_to_its_pressure()
    {
        // The equation of state gives the pressure of a cold liquid as a small difference of large numbers.
        PureFluidModel propane = Fluid.LoadPure("n-Propane");

        PureFluidState liquid = propane.StateAt(T, 100, P, 1);

        double expected = 1 / (liquid.MolarDensity * propane.Constant(Property.GasConstant) * 100);
        AssertAreClose(expected, liquid[Property.CompressibilityFactor], 1e-14);
    }

    [TestMethod]
    public void Defect_02_7_5_derivatives_of_second_order_are_exact_in_a_very_dilute_gas()
    {
        // The derivative approaches a constant at zero density. At 1e-8 mol/m³ the original returns 2.0006151797e-4.
        PureFluidModel propane = Fluid.LoadPure("n-Propane");
        double Curvature(double density) =>
            propane.StateAt(T, 400, Rho, density).SecondPartialDerivative(H, Rho, T, Rho, T);

        AssertAreClose(2.00069184e-4, Curvature(1e-8), 1e-8);
        AssertAreClose(Curvature(1e-6), Curvature(1e-8), 1e-8);
    }

    [TestMethod]
    public void Defect_02_B8_the_derivative_of_the_splined_density_is_its_derivative()
    {
        // The original returns 0.04241853276, 0.06900643793 and 0.04980955295. The expected values are finite
        // differences of its own splined density.
        PureFluidModel fluid = Fluid.LoadPure("R134a");
        double Derivative(double quality) =>
            fluid.StateAt(P, 5e5, Q, quality).SplinedDensity(0.1).MolarDensityPerPressure;

        AssertAreClose(0.04200579997, Derivative(0.02), 1e-7);
        AssertAreClose(0.0674427198, Derivative(0.05), 1e-7);
        AssertAreClose(0.04822072653, Derivative(0.08), 1e-7);
    }

    [TestMethod]
    public void Defect_02_B10_the_splined_density_depends_on_the_end_quality()
    {
        // The original repeats the first answer when the same state is asked again with another end quality.
        PureFluidState state = Fluid.LoadPure("R134a").StateAt(P, 5e5, Q, 0.05);

        AssertAreClose(7244.38376410871, state.SplinedDensity(0.1).MolarDensity, 1e-10);
        AssertAreClose(11166.031736265735, state.SplinedDensity(0.3).MolarDensity, 1e-10);
    }

    [TestMethod]
    public void Defect_05_B1_the_reducing_mass_density_is_available()
    {
        AssertAreClose(17873.72799560906 * 0.018015268, CoolProp.Props1SI("Water", "rhomass_reducing"), 1e-12);
    }

    [TestMethod]
    public void Defect_05_B2_the_Gibbs_energy_along_saturation_does_not_depend_on_the_quality()
    {
        // Liquid and vapour have the same Gibbs energy. The original returns -4129.58 J/(kg·K) at a quality of 0.5.
        PureFluidModel water = Fluid.LoadPure("Water");

        foreach (double quality in new[] { 0, 0.5, 1 })
        {
            PureFluidState state = water.StateAt(T, 300, Q, quality);
            Assert.AreEqual(-392.8804, state.SaturationDerivative(Property.MassGibbsEnergy, T), 1e-4);
        }

        double enthalpySlope = water.StateAt(T, 300, Q, 0.5).SaturationDerivative(Property.MassEnthalpy, T);
        Assert.AreEqual(2994.99, enthalpySlope, 0.01); // The original returns 1909.15.
    }

    [TestMethod]
    public void Defect_05_B5_temperature_with_enthalpy_or_internal_energy_works_per_kilogram()
    {
        PureFluidState gas = Fluid.LoadPure("Water").StateAt(T, 500, P, 1e5);

        AssertAreClose(1e5, CoolProp.PropsSI("P", "Hmass", gas.MassEnthalpy, "T", 500, "Water"), 1e-9);
        AssertAreClose(1e5, CoolProp.PropsSI("P", "Umass", gas.MassInternalEnergy, "T", 500, "Water"), 1e-9);
    }

    [TestMethod]
    public void Defect_05_B9_the_virial_coefficients_have_units()
    {
        // The original declares them as numbers without a unit, but (Z - 1) / rho is a molar volume.
        PureFluidState steam = Fluid.LoadPure("Water").StateAt(T, 500, Rho, 0.01);

        double apparent = (steam[Property.CompressibilityFactor] - 1) / 0.01;

        AssertAreClose(-1.69590e-4, apparent, 1e-5);
        AssertAreClose(apparent, steam[Property.SecondVirialCoefficient], 1e-5);
        Assert.AreEqual("m^3/mol", CoolProp.DescribeProperty("Bvirial").Units);
        Assert.AreEqual("m^6/mol^2", CoolProp.DescribeProperty("Cvirial").Units);
    }

    [TestMethod]
    public void Defect_05_B10_properties_of_a_uniform_fluid_are_refused_for_a_mixture_of_liquid_and_vapour()
    {
        // The original returns a heat capacity of 2069.6 J/(kg·K), which neither phase has. The true one is infinite,
        // because the temperature stays the same while the fluid boils.
        PureFluidModel water = Fluid.LoadPure("Water");
        PureFluidState mixture = water.StateAt(T, 300, Q, 0.5);

        foreach (Property property in new[]
        {
            Property.MassIsobaricHeatCapacity,
            Property.SpeedOfSound,
            Property.IsothermalCompressibility,
            Property.PhaseIdentificationParameter,
        })
        {
            Assert.ThrowsException<PropertyNotAvailableException>(() => mixture[property]);
        }

        Assert.AreEqual(4180.9, water.StateAt(T, 300, Q, 0).MassIsobaricHeatCapacity, 0.1);
        Assert.AreEqual(1914.1, water.StateAt(T, 300, Q, 1).MassIsobaricHeatCapacity, 0.1);
    }

    [TestMethod]
    [DataRow("Water", 500, 1e5)]
    [DataRow("R134a", 300, 2e5)]
    [DataRow("Helium", 10, 1e6)]
    public void Defect_02_B2_the_chemical_potential_of_a_pure_fluid_is_its_Gibbs_energy(
        string fluid, double temperature, double pressure)
    {
        // The original uses the critical instead of the reducing constants. For R134a and helium they differ, and at
        // 372.827 K and 3685.12 mol/m³ it returns -19710.36 J/mol for R134a instead of -19690.44 J/mol.
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(T, temperature, P, pressure);

        AssertAreClose(state[Property.MolarGibbsEnergy], state.ChemicalPotential, 1e-14);
    }
}
