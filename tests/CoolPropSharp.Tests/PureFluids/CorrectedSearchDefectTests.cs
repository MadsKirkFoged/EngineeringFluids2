using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Proven errors of CoolProp 8.1.0 in the search for the state that belongs to two properties. docs/DIFFERENCES.md
/// lists them under the same references. Results of the original in the comments were recorded from its DLL.
/// </summary>
[TestClass]
public class CorrectedSearchDefectTests
{
    [TestMethod]
    public void Defect_03_12_2_pressure_and_density_do_not_lead_far_below_the_range()
    {
        // The original returns 1.85 K. The equation begins at 213 K.
        PureFluidModel glycol = Fluid.LoadPure("PropyleneGlycol");

        Assert.ThrowsException<OutOfRangeException>(
            () => glycol.StateAt(P, 2.655040985688094e-8, Rho, 6.787579698102688e-8));
    }

    /// <summary>At the temperature that belongs to these values the fluid is unstable, or it is a superheated liquid.</summary>
    [TestMethod]
    [DataRow("Water", 100, 5000, DisplayName = "Water; original 547.57 K")]
    [DataRow("CarbonDioxide", 100000, 5000)]
    [DataRow("Nitrogen", 10000, 5000)]
    [DataRow("PropyleneGlycol", 0.00014876502430795702, 11636.49997272296)]
    [DataRow("p-Xylene", 42.48860170994564, 4000)]
    [DataRow("R161", 4.84813802347852, 9373.539314484608)]
    public void Defect_03_12_2_a_fluid_below_the_pressure_of_the_triple_point_is_a_gas_or_a_cold_liquid(
        string fluid, double pressure, double density) =>
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure(fluid).StateAt(P, pressure, Rho, density));

    [TestMethod]
    public void Defect_03_12_3_pressure_and_enthalpy_lead_to_a_state_with_this_enthalpy()
    {
        // The original returns 387.030 K and 6677.0 mol/m³, where the enthalpy is 461561.85 J/kg.
        PureFluidModel fluid = Fluid.LoadPure("R152A");

        PureFluidState state = fluid.StateAt(P, 4596473.185579513, Property.MassEnthalpy, 492684.4814830386);

        AssertAreClose(4827.1166, state.MolarDensity, 1e-7);
        PureFluidState again = fluid.StateAt(T, state.Temperature, Rho, state.MolarDensity);
        AssertAreClose(492684.4814830386, again.MassEnthalpy, 1e-9);
        AssertAreClose(4596473.185579513, again.Pressure, 1e-9);
    }

    [TestMethod]
    public void Defect_03_14_1_the_quality_of_a_single_phase_is_always_minus_one()
    {
        // The original returns -1, 1000, -1000 or 10000, depending on the inputs.
        PureFluidState gas = Fluid.LoadPure("Water").StateAt(T, 500, P, 1e5);

        Assert.IsNull(gas.VapourQuality);
        Assert.AreEqual(-1, CoolProp.PropsSI("Q", "Dmolar", gas.MolarDensity, "Smolar", gas[S], "Water"));
        Assert.AreEqual(-1, CoolProp.PropsSI("Q", "T", 500, "Smolar", gas[S], "Water"));
    }

    [TestMethod]
    public void Defect_03_15_4_enthalpy_and_entropy_out_of_reach_are_refused()
    {
        // The original returns 75.34034196105975 K and 87016.02938777304 mol/m³, but that state has another enthalpy.
        PureFluidModel nitrogen = Fluid.LoadPure("Nitrogen");
        double enthalpyOfOriginal = nitrogen.Equations.Equation.At(75.34034196105975, 87016.02938777304).Enthalpy;

        AssertAreClose(309_891, enthalpyOfOriginal, 1e-5);
        Assert.ThrowsException<OutOfRangeException>(
            () => nitrogen.StateAt(H, 7113.868313715388, S, 1.6771441124182047));
    }

    [TestMethod]
    [DataRow(274.0, 1e8)]
    [DataRow(277.327, 5e7)]
    [DataRow(277.327, 7.6e7)] // The original returns 8.17e9 Pa.
    [DataRow(277.327, 2e8)]
    [DataRow(277.327, 6e8)]
    [DataRow(285.0, 1e8)]
    [DataRow(300.0, 5e8)]
    public void Defect_03_17_6_temperature_and_energy_of_cold_compressed_water_do_not_lead_to_impossible_pressures(
        double temperature, double pressure)
    {
        PureFluidModel water = Fluid.LoadPure("Water");
        double energy = water.StateAt(T, temperature, P, pressure)[U];

        PureFluidState again = water.StateAt(T, temperature, U, energy);

        AssertAreClose(pressure, again.Pressure, 1e-6);
    }

    [TestMethod]
    public void Defect_03_17_6_density_and_entropy_lead_to_a_stable_state()
    {
        // The original returns 2.354 K, where the heat capacity is -229.9 J/(mol·K).
        PureFluidState state = Fluid.LoadPure("Helium").StateAt(Rho, 96894.37646845757, S, 24.562641304526206);

        AssertAreClose(163.83136, state.Temperature, 1e-7);
        AssertAreClose(9.786e8, state.Pressure, 1e-3);
        Assert.IsTrue(state[Property.MolarIsochoricHeatCapacity] > 0);
    }

    /// <summary>The states that the original returns have a negative heat capacity.</summary>
    [TestMethod]
    [DataRow("Fluorine", 10360.181675902293, 0.11719781860472529)]
    [DataRow("SulfurHexafluoride", 384609.86645166733, -3.3497654396344325)]
    [DataRow("R12", 517156.1513002121, -363.9598504005874)]
    [DataRow("R23", 284169.94997313735, -203.51376572254637)]
    public void Defect_03_17_6_enthalpy_and_entropy_do_not_lead_to_an_unstable_fluid(
        string fluid, double enthalpy, double entropy) =>
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure(fluid).StateAt(H, enthalpy, S, entropy));

    [TestMethod]
    public void Defect_03_17_8_all_pairs_are_available_as_text_and_per_kilogram()
    {
        PureFluidState steam = Fluid.LoadPure("Water").StateAt(T, 400, Q, 1);

        double temperature = CoolProp.PropsSI("T", "Smolar", steam[S], "Q", 1, "Water");

        AssertAreClose(400, temperature, 1e-9);
    }

    [TestMethod]
    public void Defect_03_20_a_state_is_found_from_its_own_properties()
    {
        // The original does not find this state of R410A from its density and enthalpy.
        PureFluidModel fluid = Fluid.LoadPure("R410A");
        PureFluidState state = fluid.StateAt(T, 217.09, P, 2.70e7);

        AssertAreClose(217.09, fluid.StateAt(Rho, state.MolarDensity, H, state[H]).Temperature, 1e-9);
    }

    [TestMethod]
    public void Defect_03_20_temperature_and_enthalpy_lead_to_a_state_with_this_enthalpy()
    {
        // The enthalpy has a minimum along this isotherm. The original refuses the input.
        PureFluidModel decane = Fluid.LoadPure("n-Decane");
        const double Temperature = 685.0890598880454;
        const double Enthalpy = 107916.27097368424;

        PureFluidState state = decane.StateAt(T, Temperature, H, Enthalpy);

        AssertAreClose(Enthalpy, decane.StateAt(T, Temperature, Rho, state.MolarDensity)[H], 1e-9);
    }

    [TestMethod]
    [DataRow("R11", 3466191.035822681, 1728.6233230566015, 184.06982294609918, DisplayName = "R11; original 141.47 K")]
    [DataRow("R11", 8644574.19557384, 1766.0444349880656, 167.847316079720, DisplayName = "R11; original 132.67 K")]
    [DataRow("Fluorine", 34073.657, 1700.7736, 54.393566704955, DisplayName = "Fluorine; original 38.14 K")]
    public void Defect_03_12_2_pressure_and_density_lead_to_the_temperature_within_the_range(
        string fluid, double pressure, double massDensity, double temperature)
    {
        // Below its range the equation has a second solution, and that is what the original returns.
        PureFluidModel model = Fluid.LoadPure(fluid);

        PureFluidState state = model.StateAt(P, pressure, Property.MassDensity, massDensity);

        Assert.IsTrue(state.Temperature >= model.Constant(Property.MinimumTemperature));
        AssertAreClose(temperature, state.Temperature, 1e-10);
    }

    [TestMethod]
    [DataRow("R22", 31662.065795972034, 93.78089144126687, 19848.1858163836, DisplayName = "R22; original 555.07")]
    [DataRow("MD2M", -465636.024604355, -1409.3650516121668, 3013.2502893, DisplayName = "MD2M; original 11.86")]
    public void Defect_03_20_enthalpy_and_entropy_lead_to_a_state_with_both(
        string fluid, double massEnthalpy, double massEntropy, double density)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);

        PureFluidState state = model.StateAt(
            Property.MassEnthalpy, massEnthalpy, Property.MassEntropy, massEntropy);

        AssertAreClose(density, state.MolarDensity, 1e-9);
        PureFluidState again = model.StateAt(T, state.Temperature, Rho, state.MolarDensity);
        AssertAreClose(massEnthalpy, again.MassEnthalpy, 1e-9);
        AssertAreClose(massEntropy, again.MassEntropy, 1e-9);
    }

    [TestMethod]
    [DataRow("MethylLinolenate", 771.7436930616927, Property.MolarEntropy, 207.31287052353397, 748.7464736,
        DisplayName = "Methyl linolenate; original 16040.96 mol/m³ and 2.2e12 Pa")]
    [DataRow("Air", 132.53031870976793, Property.MolarEnthalpy, 3858.2895327840447, 16343.859217651,
        DisplayName = "Air; original 28190.28 mol/m³ and 5.6e7 Pa")]
    [DataRow("SulfurHexafluoride", 308.69947090180204, Property.MolarEnthalpy, 34236.3557973292, 10184.236834158,
        DisplayName = "Sulfur hexafluoride; original 6793.42 mol/m³, where compression lowers the pressure")]
    [DataRow("Water", 625.0391934975628, Property.MolarEnthalpy, 28143.82896279396, 42614.669998534686,
        DisplayName = "Water; original 15588.97 mol/m³, where compression lowers the pressure")]

    [DataRow("Methane", 579.13, Property.MolarEnthalpy, 25853.09, 6703.0645988,
        DisplayName = "Methane, whose enthalpy has a minimum along the isotherm")]
    [DataRow("Fluorine", 151.6351489260003, Property.MolarEnthalpy, 4136.272669945571, 29605.0025874834,
        DisplayName = "Fluorine, very close to this minimum; the original refuses")]
    public void Defect_03_20_temperature_and_an_energy_lead_to_a_state_with_both(
        string fluid, double temperature, Property energy, double value, double density)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);

        PureFluidState state = model.StateAt(T, temperature, energy, value);

        AssertAreClose(density, state.MolarDensity, 1e-9);
        AssertAreClose(value, model.StateAt(T, temperature, Rho, state.MolarDensity)[energy], 1e-10);
    }

    [TestMethod]
    public void Defect_03_20_the_density_belongs_to_the_enthalpy_and_not_to_the_boiling_liquid_beside_it()
    {
        // The original returns 19776.6487 mol/m³ and a quality of 1.3e-12.
        PureFluidModel fluid = Fluid.LoadPure("R22");

        PureFluidState state = fluid.StateAt(Property.MassEnthalpy, 34176.05685263251, P, 0.9940509771635822);

        AssertAreClose(19777.145925011, state.MolarDensity, 1e-10);
    }
}
