using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>Tests fugacity and chemical potential with their definitions.</summary>
[TestClass]
public class FugacityTests
{
    [TestMethod]
    [DataRow("Water", 300, 1e5)]
    [DataRow("CarbonDioxide", 320, 1e7)]
    [DataRow("n-Propane", 400, 2e6)]
    public void The_fugacity_is_the_pressure_multiplied_with_its_coefficient(
        string fluid, double temperature, double pressure)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(T, temperature, P, pressure);

        AssertAreClose(state.FugacityCoefficient * pressure, state.Fugacity, 1e-8);
    }

    [TestMethod]
    public void The_fugacity_of_a_thin_gas_is_its_pressure()
    {
        PureFluidState gas = Fluid.LoadPure("Nitrogen").StateAt(T, 300, P, 1);

        AssertAreClose(1, gas.Fugacity, 1e-7);
        AssertAreClose(1, gas.FugacityCoefficient, 1e-7);
    }

    [TestMethod]
    public void The_logarithm_of_the_fugacity_rises_like_the_chemical_potential()
    {
        PureFluidModel methane = Fluid.LoadPure("Methane");
        PureFluidState thin = methane.StateAt(T, 250, P, 1e5);
        PureFluidState dense = methane.StateAt(T, 250, P, 1e7);

        double thermalEnergy = methane.Constant(Property.GasConstant) * 250;
        double expected = thermalEnergy * Math.Log(dense.Fugacity / thin.Fugacity);

        AssertAreClose(expected, dense.ChemicalPotential - thin.ChemicalPotential, 1e-10);
    }

    [TestMethod]
    public void Liquid_and_vapour_in_equilibrium_have_the_same_fugacity()
    {
        PureFluidModel ammonia = Fluid.LoadPure("Ammonia");
        PureFluidState liquid = ammonia.StateAt(T, 300, Q, 0);
        PureFluidState mixture = ammonia.StateAt(T, 300, Q, 0.3);
        PureFluidState vapour = ammonia.StateAt(T, 300, Q, 1);

        AssertAreClose(liquid.Fugacity, vapour.Fugacity, 1e-9);
        AssertAreClose(liquid.Fugacity, mixture.Fugacity, 1e-9);
        Assert.ThrowsException<PropertyNotAvailableException>(() => mixture.FugacityCoefficient);
    }

    /// <summary>
    /// At 86 K propane boils at 0.0002 Pa. The equation gives this pressure for the liquid with an error of 0.6 %, because it is a
    /// tiny difference of large terms.
    /// </summary>
    [TestMethod]
    public void A_cold_liquid_has_the_coefficient_that_belongs_to_the_pressure_of_the_state()
    {
        PureFluidState liquid = Fluid.LoadPure("n-Propane").StateAt(T, 86, Q, 0);

        AssertAreClose(liquid.Fugacity / liquid.Pressure, liquid.FugacityCoefficient, 1e-14);
    }

    /// <summary>
    /// These vapours are almost ideal. The superancillary functions give a wrong pressure at such temperatures, for methyl oleate
    /// by 31 %, but the density is right.
    /// </summary>
    [TestMethod]
    [DataRow("n-Propane", 86)]
    [DataRow("1-Butene", 87.8)]
    [DataRow("MethylOleate", 253.47)]
    public void The_coefficient_of_a_cold_vapour_does_not_depend_on_the_table_of_the_pressure(string fluid, double temperature)
    {
        PureFluidState vapour = Fluid.LoadPure(fluid).StateAt(T, temperature, Q, 1);

        AssertAreClose(1, vapour.FugacityCoefficient, 1e-8);
    }

    [TestMethod]
    [DataRow("n-Propane", 86)]
    [DataRow("1-Butene", 87.8)]
    [DataRow("MethylOleate", 253.47)]
    [DataRow("PropyleneGlycol", 213)]
    public void Cold_liquid_and_vapour_have_the_same_coefficient_if_their_equilibrium_is_calculated(
        string fluid, double temperature)
    {
        PureFluidModel model = Fluid.LoadPure(fluid, new PureFluidOptions { UseSuperancillaries = false });
        PureFluidState liquid = model.StateAt(T, temperature, Q, 0);
        PureFluidState vapour = model.StateAt(T, temperature, Q, 1);

        AssertAreClose(vapour.FugacityCoefficient, liquid.FugacityCoefficient, 1e-11);
    }
}
