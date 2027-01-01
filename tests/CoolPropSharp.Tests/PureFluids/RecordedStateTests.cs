using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// States that are hard to find: next to the critical point, close to freezing or beside a second solution. The
/// expected values were recorded from the DLL of CoolProp 8.1.0 unless a comment says otherwise. The comparison with
/// that DLL found most of them as errors of an earlier version of this library.
/// </summary>
[TestClass]
public class RecordedStateTests
{
    [TestMethod]
    [DataRow("PropyleneGlycol", -664848.5348499189, -1993.283552406121, 214.13652046, 14402.146091296)]
    [DataRow("MethylLinolenate", -872886.6848929081, -2030.788155855674, 263.605643518, 3152.2442176901)]
    public void A_cold_liquid_is_found_from_enthalpy_and_entropy(
        string fluid, double massEnthalpy, double massEntropy, double temperature, double density)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(
            Property.MassEnthalpy, massEnthalpy, Property.MassEntropy, massEntropy);

        AssertAreClose(temperature, state.Temperature, 1e-10);
        AssertAreClose(density, state.MolarDensity, 1e-10);
    }

    [TestMethod]
    public void A_cold_liquid_is_found_from_molar_enthalpy_and_entropy()
    {
        PureFluidState state = Fluid.LoadPure("MD4M").StateAt(H, -271313.57874169276, S, -750.2491774559724);

        AssertAreClose(216.368142303, state.Temperature, 1e-10);
        AssertAreClose(2106.1266235347, state.MolarDensity, 1e-10);
    }

    [TestMethod]
    public void A_little_liquid_and_much_thin_vapour_are_found_from_enthalpy_and_entropy()
    {
        PureFluidState state = Fluid.LoadPure("PropyleneGlycol").StateAt(
            Property.MassEnthalpy, -666525.7559913804, Property.MassEntropy, -2001.132433758297);

        AssertAreClose(213.23282399971, state.Temperature, 1e-10);
        Assert.AreEqual(8.8492e-8, state.VapourQuality!.Value, 1e-12);
    }

    [TestMethod]
    [DataRow("R152A", 4538866.221648788, Property.MassEnthalpy, 480438.48658187286, 386.66789182, 5426.705185926)]
    [DataRow("R123", 3667434.014030795, Property.MolarInternalEnergy, 64848.84216985335, 456.845601016, 4180.26732)]
    public void A_state_next_to_the_critical_point_is_found_from_pressure_and_an_energy(
        string fluid, double pressure, Property energy, double value, double temperature, double density)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(P, pressure, energy, value);

        AssertAreClose(temperature, state.Temperature, 1e-10);
        AssertAreClose(density, state.MolarDensity, 1e-8);
    }

    [TestMethod]
    public void A_liquid_colder_than_the_range_of_the_equation_is_found_from_pressure_and_density()
    {
        PureFluidState state = Fluid.LoadPure("R245fa").StateAt(P, 16413892.613032889, Rho, 12396.393129662516);

        AssertAreClose(169.3395, state.Temperature, 1e-11);
    }

    [TestMethod]
    [DataRow("Benzene", 195.0718, 7341000, null, 12632.785353864)]
    [DataRow("CarbonDioxide", 295.004, 8852758, Phase.Supercritical, 18760.316605467)]
    [DataRow("DimethylCarbonate", 502.19869224767274, 4061364.1075306423, Phase.Supercritical, 8249.8916141982)]
    [DataRow("R152A", 544.0413003230564, 13201635.236854535, Phase.Gas, 3827.3488562)]
    [DataRow("R507A", 292.1550921386748, 1703085.975558139, Phase.Supercritical, 10949.790155027)]
    public void The_density_follows_from_temperature_and_pressure(
        string fluid, double temperature, double pressure, Phase? imposedPhase, double density)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(T, temperature, P, pressure, imposedPhase);

        AssertAreClose(density, state.MolarDensity, 1e-10);
    }

    [TestMethod]
    [DataRow("Oxygen", 160.08856691138254, -126.85990302092004, null, 26922.955054018)]
    [DataRow("R14", 196.48525728633328, 23037.96206023066, Phase.Liquid, 15181.03072)]
    [DataRow("R507A", 343.6782966281681, 34022.2258186807, null, 4639.0224376382)]
    [DataRow("SES36", 450.491257121428, 86070.6498093653, null, 2289.7225551354)]
    public void The_density_is_found_where_the_enthalpy_or_the_pressure_hardly_depends_on_it(
        string fluid, double temperature, double enthalpy, Phase? imposedPhase, double density)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(T, temperature, H, enthalpy, imposedPhase);

        AssertAreClose(density, state.MolarDensity, 1e-9);
    }

    [TestMethod]
    public void A_supercritical_phase_imposed_on_a_liquid_gives_the_liquid()
    {
        PureFluidState state = Fluid.LoadPure("Nitrogen").StateAt(
            T, 104.75969847786426, P, 1913349.25506958, Phase.Supercritical);

        AssertAreClose(23773.2493172061, state.MolarDensity, 1e-10);
    }

    [TestMethod]
    public void The_density_is_exact_where_the_pressure_hardly_depends_on_it()
    {
        // This is the density from which the pressure was calculated. The original returns 4641.168 mol/m³, where the
        // pressure is right to 1e-11 only.
        PureFluidState state = Fluid.LoadPure("HFE143m").StateAt(T, 377.9175804166162, P, 3644942.587546099);

        AssertAreClose(4647.687210018582, state.MolarDensity, 1e-7);
    }

    [TestMethod]
    public void An_imposed_gas_may_be_denser_than_the_saturated_vapour()
    {
        PureFluidModel glycol = Fluid.LoadPure("PropyleneGlycol");

        PureFluidState gas = glycol.StateAt(T, 259.3072534710727, S, 110.58326737661264, Phase.Gas);

        AssertAreClose(0.009360466650638, gas.MolarDensity, 1e-9);
        Assert.IsTrue(gas.MolarDensity > glycol.StateAt(T, 259.3072534710727, Q, 1).MolarDensity);
    }

    [TestMethod]
    public void An_imposed_liquid_must_have_the_entropy_of_a_liquid()
    {
        PureFluidModel water = Fluid.LoadPure("Water");
        PureFluidState steam = water.StateAt(T, 400, P, 1e5);

        Assert.ThrowsException<SolutionNotFoundException>(() => water.StateAt(T, 400, S, steam[S], Phase.Liquid));
    }
}
