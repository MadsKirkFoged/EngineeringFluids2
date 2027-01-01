using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// States at the ends of what a search can reach: next to the critical point, next to the greatest density of cold water, extremely
/// thin gases, very dense fluids and inputs without a solution. Most of them were once refused or got a wrong result. The expected
/// temperatures and densities are those of the DLL of CoolProp 8.1.0 unless a comment says otherwise.
/// </summary>
[TestClass]
public sealed class SearchLimitTests
{
    /// <summary>
    /// No water is so dense at this pressure. Once, the lowest temperature was returned, at which the pressure is a hundred times
    /// higher. The original returns such a temperature for 999.95 kg/m³, and no number for the others.
    /// </summary>
    [TestMethod]
    [DataRow("Water", 101325, 1000)]
    [DataRow("Water", 10000, 1000.02)]
    [DataRow("Water", 1000, 999.95)]
    [DataRow("HeavyWater", 101325, 1106)]
    public void A_density_above_the_maximum_of_cold_water_is_refused(string fluid, double pressure, double density) =>
        Assert.ThrowsException<OutOfRangeException>(
            () => Fluid.LoadPure(fluid).StateAt(P, pressure, Property.MassDensity, density));

    /// <summary>
    /// These densities are a little below the maximum. The pressures were calculated from the temperatures. Rounding of the density
    /// counts here, so the original is up to 7 mK away.
    /// </summary>
    [TestMethod]
    [DataRow(1406.046089970709, 55504.325421119014, 277.2742800943949)]
    [DataRow(832.4461246346146, 55504.27091631588, 277.470358395668)]
    [DataRow(1026.9949583192522, 55504.321295570866, 277.1893260251237)]
    public void Of_two_temperatures_of_cold_water_the_warmer_one_is_found(double pressure, double density, double temperature)
    {
        PureFluidModel water = Fluid.LoadPure("Water");

        PureFluidState state = water.StateAt(P, pressure, Rho, density);

        AssertAreClose(temperature, state.Temperature, 1e-9);
        AssertAreClose(pressure, water.StateAt(T, state.Temperature, Rho, density).Pressure, 1e-6);
    }

    [TestMethod]
    public void The_critical_point_of_every_fluid_is_found_from_enthalpy_and_entropy()
    {
        foreach (string name in Fluid.Names)
        {
            PureFluidModel fluid = Fluid.LoadPure(name);
            double temperature = fluid.Constant(Property.CriticalTemperature);
            PureFluidState critical = fluid.StateAt(T, temperature, Rho, fluid.Constant(Property.CriticalMolarDensity));

            PureFluidState state = fluid.StateAt(H, critical[H], S, critical[S]);

            AssertAreClose(temperature, state.Temperature, 1e-6);
        }
    }

    [TestMethod]
    [DataRow("Water", 806.0702308877111, H, 48920.45884491134, 17873.727944406044)]
    [DataRow("CarbonDioxide", 362.52800072411964, U, 16619.85917486498, 10624.905587175586)]
    [DataRow("Oxygen", 241.97745482771714, H, 4655.765218008715, 13342.189355472603)]
    public void A_fluid_with_exactly_the_critical_density_is_found(
        string fluid, double temperature, Property energy, double value, double density) =>
        AssertAreClose(density, Fluid.LoadPure(fluid).StateAt(T, temperature, energy, value).MolarDensity, 1e-9);

    /// <summary>The saturated densities are not exact enough here to tell a liquid from a boiling fluid.</summary>
    [TestMethod]
    [DataRow("1-Butene", 419.29017967066056, S, 73.21836848170658, 4240.06510526153)]
    [DataRow("Chlorine", 416.8654048801448, H, 15619.617905312343, 9363.42306295465)]
    [DataRow("Chlorine", 416.8654048801448, S, 45.47216078483957, 9363.42306295465)]
    public void A_fluid_a_hair_below_the_critical_temperature_is_found(
        string fluid, double temperature, Property energy, double value, double density) =>
        AssertAreClose(density, Fluid.LoadPure(fluid).StateAt(T, temperature, energy, value).MolarDensity, 1e-9);

    /// <summary>
    /// The enthalpy has a minimum on the way to high pressures. Once, the liquid beyond it was returned, at more than 100 MPa.
    /// </summary>
    [TestMethod]
    [DataRow("R1233zd(E)", 438.859999982291, 59243.82412127803, 3704.1511794712915)]
    [DataRow("OrthoHydrogen", 33.219814621702454, 1501.6800860674155, 15443.854941433421)]
    [DataRow("Ethylene", 282.34999999999445, 11205.619396754979, 7636.935713738237)]
    [DataRow("Methanol", 513.3795127088705, 26852.072603548826, 8785.25833049219)]
    [DataRow("R123", 456.83002580951353, 66890.67297005451, 3596.489511931199)]
    public void A_hair_below_the_critical_temperature_the_thinner_of_two_fluids_is_found(
        string fluid, double temperature, double enthalpy, double density) =>
        AssertAreClose(density, Fluid.LoadPure(fluid).StateAt(T, temperature, H, enthalpy).MolarDensity, 1e-9);

    /// <summary>
    /// The saturated densities of these fluids are wrong here, or the same for liquid and vapour. So the boiling fluid was once
    /// taken for a liquid of 100 to 300 MPa, or refused.
    /// </summary>
    [TestMethod]
    [DataRow("Chlorine", 416.8653923897859, H, 16569.80019874127, 7642384.03)]
    [DataRow("Chlorine", 416.8653923897859, S, 47.752218618731455, 7642384.03)]
    [DataRow("Chlorine", 416.8653923897859, U, 15608.329157126202, 7642384.03)]
    [DataRow("HydrogenChloride-SRK", 324.67999822258423, H, 13348.052332263527, 8313506.476)]
    [DataRow("HydrogenChloride-SRK", 324.67999822258423, S, 47.77307342867723, 8313506.476)]
    [DataRow("HydrogenChloride-SRK", 324.67999822258423, U, 12448.28135717803, 8313506.476)]
    [DataRow("Ethanol-SRK", 514.7099989146037, H, 38990.26681427096, 6268009.086)]
    public void A_boiling_fluid_right_below_the_critical_temperature_has_the_critical_pressure(
        string fluid, double temperature, Property energy, double value, double pressure)
    {
        FluidState state = Fluid.Load(fluid).StateAt(T, temperature, energy, value);

        AssertAreClose(pressure, state.Pressure, 1e-8);
        AssertAreClose(value, state[energy], 1e-11);
    }

    [TestMethod]
    public void A_boiling_fluid_right_below_the_critical_temperature_is_found_without_superancillary_functions()
    {
        PureFluidModel fluid = Fluid.LoadPure("n-Propane", new PureFluidOptions { UseSuperancillaries = false });

        PureFluidState state = fluid.StateAt(T, 369.8899963011, H, 24482.589268542917);

        AssertAreClose(4251164.35, state.Pressure, 1e-8);
    }

    /// <summary>By rounding, the equations of these fluids are unstable at the critical point itself.</summary>
    [TestMethod]
    [DataRow("Benzene")]
    [DataRow("CycloHexane")]
    [DataRow("Ethane")]
    [DataRow("EthyleneOxide")]
    [DataRow("HFE143m")]
    [DataRow("Neopentane")]
    public void The_critical_point_is_found_from_enthalpy_and_entropy(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double temperature = fluid.Constant(Property.CriticalTemperature);
        PureFluidState wanted = fluid.StateAt(T, temperature, Rho, fluid.Constant(Property.CriticalMolarDensity));

        PureFluidState state = fluid.StateAt(H, wanted[H], S, wanted[S]);

        AssertAreClose(temperature, state.Temperature, 1e-7);
        AssertAreClose(wanted.Pressure, state.Pressure, 1e-6);
    }

    /// <summary>
    /// The equation of Xiang and Deiters gives cold helium a negative heat capacity. Temperature and pressure lead to these states
    /// all the same, so enthalpy and entropy must do so, too. The original has no such equation for helium.
    /// </summary>
    [TestMethod]
    [DataRow(-30.76892098915581, -7.7668678267605, 2.9644682577920434, 20141.65437146409)]
    [DataRow(-30.163132226909713, -7.8576744053352785, 2.9676196208490095, 55412.765424739046)]
    [DataRow(-34.496657470552826, -9.803630644242727, 2.6055836, 100000)]
    [DataRow(46.93763082902805, 8.136240444626125, 5.28063359414201, 239380.95674385905)]
    public void Cold_helium_with_another_equation_is_found_from_enthalpy_and_entropy(
        double enthalpy, double entropy, double temperature, double pressure)
    {
        PureFluidModel helium = Fluid.LoadPure("Helium").WithEquation(GeneralisedEquation.XiangDeiters);

        PureFluidState state = helium.StateAt(H, enthalpy, S, entropy);

        AssertAreClose(temperature, state.Temperature, 1e-10);
        AssertAreClose(pressure, state.Pressure, 1e-9);
    }

    [TestMethod]
    [DataRow(210_000)]
    [DataRow(300_000)]
    public void Cold_helium_with_another_equation_survives_a_round_trip(double pressure)
    {
        PureFluidModel helium = Fluid.LoadPure("Helium").WithEquation(GeneralisedEquation.XiangDeiters);
        for (double temperature = 2.3; temperature < 3.7; temperature += 0.1)
        {
            PureFluidState wanted = helium.StateAt(T, temperature, P, pressure);

            PureFluidState state = helium.StateAt(H, wanted[H], S, wanted[S]);

            AssertAreClose(temperature, state.Temperature, 1e-10);
            AssertAreClose(wanted.MolarDensity, state.MolarDensity, 1e-10);
        }
    }

    [TestMethod]
    [DataRow(4517.075)]
    [DataRow(4517.075003210524)]
    [DataRow(4517.075003210525)]
    public void Air_at_its_critical_temperature_is_found_from_density_and_enthalpy(double enthalpy)
    {
        PureFluidState state = Fluid.LoadPure("Air").StateAt(Rho, 11830.8, H, enthalpy);

        AssertAreClose(132.5306, state.Temperature, 1e-9);
    }

    /// <summary>At the end of the bubble and dew curves liquid and vapour are the same, so there is nothing to choose.</summary>
    [TestMethod]
    [DataRow("R410A", 344.4939999999894, 4901186.203529443, 6324)]
    [DataRow("R404A", 345.27, 3734800, 4940)]
    public void A_blend_at_the_end_of_its_curves_is_found_from_temperature_and_pressure(
        string fluid, double temperature, double pressure, double density) =>
        AssertAreClose(density, Fluid.LoadPure(fluid).StateAt(T, temperature, P, pressure).MolarDensity, 1e-9);

    /// <summary>
    /// Half a microkelvin below the end, the curves of R404A still have a liquid of 4955 mol/m3 and a vapour of 4916 mol/m3. The original
    /// refuses this state, too.
    /// </summary>
    [TestMethod]
    public void A_blend_that_boils_just_below_the_end_of_its_curves_is_not_found_from_temperature_and_pressure() =>
        Assert.ThrowsException<AmbiguousStateException>(
            () => Fluid.LoadPure("R404A").StateAt(T, 345.2699994862955, P, 3734751.4351200704));

    /// <summary>
    /// The curves of R410A say that this fluid does not boil, but according to its equation it is slightly unstable. From
    /// temperature and density it is accepted, so it is also the result here, where no other has both values.
    /// </summary>
    [TestMethod]
    public void A_blend_between_its_curves_and_its_equation_is_found_from_enthalpy_and_entropy()
    {
        PureFluidState state = Fluid.LoadPure("R410A").StateAt(H, 26763.65739173671, S, 110.22985731884775);

        AssertAreClose(344.42921984354973, state.Temperature, 1e-9);
        AssertAreClose(6314.278977118798, state.MolarDensity, 1e-9);
    }

    [TestMethod]
    [DataRow("Air", 8.209845045188889E-08, 79044.56625436054, 2278.6289748397553)]
    [DataRow("Air", 1e-6, 79044.56625436054, 2278.6289748397544)]
    [DataRow("Argon", 2.625033836221056E-10, 47427.67026684314, 2281.702621456793)]
    public void An_extremely_thin_gas_is_found_from_pressure_and_enthalpy(
        string fluid, double pressure, double enthalpy, double temperature) =>
        AssertAreClose(temperature, Fluid.LoadPure(fluid).StateAt(P, pressure, H, enthalpy).Temperature, 1e-11);

    [TestMethod]
    [DataRow("n-Propane", 0.00017204615413701397, 2.4194531207220443E-07, 85.525)]
    [DataRow("Isopentane", 8.952745178725543E-05, 9.558513393222426E-08, 112.65)]
    public void A_gas_at_the_triple_temperature_is_found_from_pressure_and_density(
        string fluid, double pressure, double density, double temperature) =>
        AssertAreClose(temperature, Fluid.LoadPure(fluid).StateAt(P, pressure, Rho, density).Temperature, 1e-11);

    /// <summary>
    /// Below the pressure of the triple point there is only a thin gas or a very cold liquid. Once, some densities in between were
    /// accepted: those of a stretched liquid of an extrapolated equation, or of a fluid that would boil.
    /// </summary>
    [TestMethod]
    [DataRow("HeavyWater", 349.54003607274046, 46834.201943157874)]
    [DataRow("HeavyWater", 0.6855439456660517, 16176.17186692124)]
    [DataRow("Benzene", 91.42320859725024, 4513.236795751802)]
    [DataRow("CycloHexane", 1028.112628143304, 3573.2166873463098)]
    [DataRow("CycloPropane", 24131.700035836137, 7233.778763718095)]
    [DataRow("CarbonDioxide", 1076.3348415369207, 12289.722402674111)]
    [DataRow("R11", 0.0001934301402664698, 6194.303758917637)]
    [DataRow("Methanol", 0.08479708317180075, 2632.1432168223)]
    [DataRow("R125", 0.02026754670238346, 7942.012537001575)]
    public void A_density_between_gas_and_liquid_is_refused_below_the_triple_pressure(
        string fluid, double pressure, double density) =>
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure(fluid).StateAt(P, pressure, Rho, density));

    /// <summary>
    /// In a liquid this cold the last digit of the temperature changes the pressure by more than 1e-8 of itself. That is no
    /// reason to refuse it. The densities were calculated from the temperatures.
    /// </summary>
    [TestMethod]
    [DataRow("R123", 4.226955108194449, 11580.116688663524, 166)]
    [DataRow("R22", 1188.7346724496203, 19906.54442732888, 115.73)]
    [DataRow("R22", 1.5834168771429282, 19906.534071352467, 115.73)]
    public void A_cold_liquid_is_found_from_pressure_and_density(
        string fluid, double pressure, double density, double temperature) =>
        AssertAreClose(temperature, Fluid.LoadPure(fluid).StateAt(P, pressure, Rho, density).Temperature, 1e-10);

    /// <summary>
    /// The saturated vapour that starts the search belongs to a higher temperature, and the search ended at an unstable fluid. The
    /// original does so, too. These densities belong to stable gases.
    /// </summary>
    [TestMethod]
    [DataRow("CarbonDioxide", 150, 103, 41.39394916165766)]
    [DataRow("CarbonDioxide", 159.5876329967222, 99.24647721035588, 75.64803681078094)]
    [DataRow("R507A", 100, 180, 0.05539391288141489)]
    [DataRow("R507A", 96.24204185381971, 180.9822928591994, 0.04168944320308)]
    public void A_gas_far_below_the_triple_point_is_stable(string fluid, double temperature, double entropy, double density)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(T, temperature, S, entropy);

        AssertAreClose(density, state.MolarDensity, 1e-9);
        AssertAreClose(entropy, state[S], 1e-9);
    }

    /// <summary>The equation is extrapolated down to this temperature, but it still has the liquid of the original.</summary>
    [TestMethod]
    public void A_liquid_far_below_the_triple_point_is_not_mistaken_for_a_meaningless_state()
    {
        PureFluidState state = Fluid.LoadPure("R22").StateAt(T, 84.58013799825385, P, 249928.7002496064);

        AssertAreClose(18025.33469921973, state.MolarDensity, 1e-9);
    }

    /// <summary>
    /// The vapour is so thin that a part of 5e-13 takes up more room than the liquid. It was once left out as rounding. The density
    /// is as exact as the energy allows.
    /// </summary>
    [TestMethod]
    [DataRow(T, H)]
    [DataRow(T, S)]
    [DataRow(T, U)]
    [DataRow(P, H)]
    public void A_tiny_quality_is_kept(Property first, Property energy)
    {
        PureFluidModel fluid = Fluid.LoadPure("1-Butene");
        PureFluidState wanted = fluid.StateAt(T, 90, Q, 5e-13);

        PureFluidState state = fluid.StateAt(first, wanted[first], energy, wanted[energy]);

        AssertAreClose(wanted.MolarDensity, state.MolarDensity, 0.02);
    }

    /// <summary>These densities are more than four times the critical one.</summary>
    [TestMethod]
    [DataRow("n-Dodecane-SRK", 300, 1e10, 3829.1126860398663)]
    [DataRow("n-Dodecane-SRK", 200, 7e9, 3829.3127730203296)]
    [DataRow("IsoButene-SRK", 60, 7e9, 13301.513142326068)]
    [DataRow("Nitrogen-PengRobinson", 17.5, 7e9, 41567.502739042386)]
    public void A_cubic_equation_is_solved_close_to_its_greatest_density(
        string fluid, double temperature, double pressure, double density)
    {
        string name = fluid[..fluid.LastIndexOf('-')];
        GeneralisedEquation equation = fluid.EndsWith("SRK", StringComparison.Ordinal)
            ? GeneralisedEquation.SoaveRedlichKwong
            : GeneralisedEquation.PengRobinson;
        PureFluidModel model = Fluid.LoadPure(name, new PureFluidOptions { CheckLimits = false }).WithEquation(equation);

        AssertAreClose(density, model.StateAt(T, temperature, P, pressure).MolarDensity, 1e-9);
    }

    [TestMethod]
    [DataRow("R134a", 5E-324, H, -1e30)]
    [DataRow("R14", 1e100, S, 123.5)]
    [DataRow("Air", 1e200, H, 6564.948074988045)]
    [DataRow("CarbonDioxide", 1e-30, U, 1e-200)]
    [DataRow("R152A", 1e-30, H, 42542.58182780561)]
    public void An_absurd_temperature_is_refused_with_an_error_of_this_library(
        string fluid, double temperature, Property energy, double value)
    {
        try
        {
            Fluid.LoadPure(fluid).StateAt(T, temperature, energy, value);
        }
        catch (FluidPropertyException)
        {
            return;
        }

        Assert.Fail("No fluid exists at this temperature.");
    }

    /// <summary>
    /// The original returns states with a negative heat capacity. See 03-17.6 in docs/DIFFERENCES.md.
    /// </summary>
    [TestMethod]
    [DataRow("R21", 157963.4095119889, 62.983225692669556)]
    [DataRow("R21", 133247.48665165986, 76.81287654982697)]
    [DataRow("R22", 54807.72431922135, 2.5567673905817014)]
    public void A_dense_fluid_with_a_negative_heat_capacity_is_not_returned(string fluid, double enthalpy, double entropy) =>
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure(fluid).StateAt(H, enthalpy, S, entropy));

    /// <summary>
    /// Only a stretched liquid has these values. Its pressure is lower than that of the triple point, or even negative. The
    /// original returns it. See 03-17.1 in docs/DIFFERENCES.md.
    /// </summary>
    [TestMethod]
    [DataRow("Ethanol", 19729.112822388182, -19891.82690409618)]
    [DataRow("OrthoHydrogen", 38199.18525134883, 787.8911799723625)]
    [DataRow("Neon", 61927.46055611525, -96.32228346928811)]
    public void A_stretched_liquid_is_not_returned_for_density_and_enthalpy(string fluid, double density, double enthalpy) =>
        Assert.ThrowsException<SolutionNotFoundException>(() => Fluid.LoadPure(fluid).StateAt(Rho, density, H, enthalpy));

    /// <summary>Once, a state with another energy was returned. The one that the original finds for R21 is unstable.</summary>
    [TestMethod]
    [DataRow("R22", 25507.554761370437, U, 4559.76602787141)]
    [DataRow("R22", 25104.871550623735, U, 2637.0940225371596)]
    [DataRow("R21", 20044.73626883798, S, 41.10002560351472)]
    public void A_density_without_the_wanted_energy_is_refused(string fluid, double density, Property energy, double value) =>
        Assert.ThrowsException<SolutionNotFoundException>(() => Fluid.LoadPure(fluid).StateAt(Rho, density, energy, value));

    /// <summary>
    /// At 2.2 GPa, far beyond its range, the equation of R22 lets the energy first fall and then rise with temperature. The search
    /// does not always find the state on the rising part, but it must not return one with another energy, as it once did.
    /// </summary>
    [TestMethod]
    public void A_state_far_beyond_the_range_has_the_wanted_energy_if_it_is_found()
    {
        const double Density = 25881.033586460853;
        PureFluidModel r22 = Fluid.LoadPure("R22");
        int found = 0;
        for (int i = -20; i <= 20; i++)
        {
            double energy = 6482.453999467545 * (1 + i * 1e-8);
            try
            {
                Assert.AreEqual(energy, r22.StateAt(Rho, Density, U, energy)[U], 1e-6);
                found++;
            }
            catch (SolutionNotFoundException)
            {
                // Allowed, see above.
            }
        }

        Assert.AreNotEqual(0, found);
    }
}
