using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Proven errors of CoolProp 8.1.0 with saturated states of pure fluids. docs/DIFFERENCES.md lists them under the same
/// references. Results of the original in the comments were recorded from its DLL.
/// </summary>
[TestClass]
public class CorrectedSaturationDefectTests
{
    private static readonly PureFluidOptions s_withoutSuperancillaries = new() { UseSuperancillaries = false };

    [TestMethod]
    [DataRow("n-Dodecane", 274.78853, 2.5070704, DisplayName = "n-Dodecane; the original returns 276.65 K")]
    [DataRow("EthylBenzene", 200, 1, DisplayName = "EthylBenzene; the original returns 214.02 K")]
    [DataRow("Methanol", 191.814, 2.897, DisplayName = "Methanol; the original returns 194.21 K")]
    public void Defect_03_17_2_a_cold_compressed_liquid_is_not_saturated(
        string fluid, double temperature, double pressure)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        PureFluidState state = model.StateAt(T, temperature, P, pressure);

        PureFluidState again = model.StateAt(Rho, state.MolarDensity, P, pressure);

        Assert.AreEqual(Phase.Liquid, again.Phase);
        AssertAreClose(temperature, again.Temperature, 1e-9);
    }

    [TestMethod]
    public void Defect_03_17_5_a_gas_of_extremely_low_pressure_does_not_boil()
    {
        // The vapour pressure is 8.02e-7 Pa. The original returns a boiling fluid of 253.507 K.
        PureFluidModel oleate = Fluid.LoadPure("MethylOleate");
        PureFluidState gas = oleate.StateAt(T, 256.2147736748288, P, 4.762249480790225e-7);

        PureFluidState again = oleate.StateAt(P, gas.Pressure, Rho, gas.MolarDensity);

        Assert.AreEqual(Phase.Gas, again.Phase);
        AssertAreClose(gas.Temperature, again.Temperature, 1e-9);
    }

    [TestMethod]
    public void Defect_03_17_5_the_saturation_temperature_fits_to_the_pressure()
    {
        // The original returns 216.539 K, where its table has a pressure of 2.652e-8 Pa.
        PureFluidModel glycol = Fluid.LoadPure("PropyleneGlycol");

        PureFluidState boiling = glycol.StateAt(P, 2.675e-8, Q, 0.4);

        AssertAreClose(2.675e-8, glycol.StateAt(T, boiling.Temperature, Q, 0.4).Pressure, 1e-9);
    }

    [TestMethod]
    public void Defect_03_17_5_there_is_no_negative_vapour_pressure_far_below_the_triple_point()
    {
        // The original returns -1.53e-6 Pa at 68 K.
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure("n-Propane").StateAt(T, 68, Q, 0));
    }

    [TestMethod]
    [DataRow("Water", 270, 484.692660925, DisplayName = "supercooled water")]
    [DataRow("Nitrogen", 62, 10086.9092833)]
    [DataRow("CarbonDioxide", 214, 462025.494675)]
    [DataRow("Ammonia", 194, 5366.24856445)]
    [DataRow("n-Propane", 85, 1.38567194158e-4)]
    public void The_saturation_curve_goes_on_below_the_triple_point_while_both_phases_are_in_equilibrium(
        string fluid, double temperature, double pressure)
    {
        // The pressures were recorded from the original. The equal Gibbs energies prove them.
        PureFluidModel model = Fluid.LoadPure(fluid);

        PureFluidState liquid = model.StateAt(T, temperature, Q, 0);
        PureFluidState vapour = model.StateAt(T, temperature, Q, 1);

        AssertAreClose(pressure, liquid.Pressure, 1e-9);
        double thermalEnergy = model.Constant(Property.GasConstant) * temperature;
        Assert.AreEqual(
            0, (liquid[Property.MolarGibbsEnergy] - vapour[Property.MolarGibbsEnergy]) / thermalEnergy, 1e-4);
    }

    [TestMethod]
    public void Defect_03_17_9_liquid_and_vapour_are_different_without_superancillary_functions()
    {
        // The original returns 4772.557 mol/m³ for the liquid and for the vapour.
        const double Pressure = 4692365.113462723;
        PureFluidModel acetone = Fluid.LoadPure("Acetone", s_withoutSuperancillaries);

        AssertAreClose(4756.0245, acetone.StateAt(P, Pressure, Q, 0).MolarDensity, 1e-7);
        AssertAreClose(4644.8814, acetone.StateAt(P, Pressure, Q, 1).MolarDensity, 1e-7);
    }

    [TestMethod]
    [DataRow("CycloPropane", 5575954.355506116, 398.373962064)]
    [DataRow("R134a", 4059125.322561881, 374.210164428)]
    [DataRow("Cyclopentane", 4519818.965203567, 510.747963852)]
    public void Defect_03_20_a_boiling_point_close_to_the_critical_one_is_found_without_superancillary_functions(
        string fluid, double pressure, double temperature)
    {
        // The original refuses these pressures. With superancillary functions both libraries return the same values.
        PureFluidModel model = Fluid.LoadPure(fluid, s_withoutSuperancillaries);

        AssertAreClose(temperature, model.StateAt(P, pressure, Q, 1).Temperature, 1e-11);
        AssertAreClose(temperature, Fluid.LoadPure(fluid).StateAt(P, pressure, Q, 1).Temperature, 1e-11);
    }
}
