using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// Uniform states that share two properties with a state that cannot exist. A search that takes the first one misses them.
/// Every state is known from its temperature and pressure.
/// </summary>
[TestClass]
public sealed class HiddenUniformStateTests
{
    private static readonly Property[] s_energies =
        [Property.MolarEnthalpy, Property.MolarEntropy, Property.MolarInternalEnergy];

    /// <summary>
    /// With a phase, no test of the stability follows. Enthalpy and entropy once gave gases and liquids with a negative pressure
    /// here, or no state at all.
    /// </summary>
    [TestMethod]
    [DataRow("Ethanol[0.1]&Water[0.9]", 322.2130774807711, 11477197.001986032, Phase.Liquid)]
    [DataRow("Ethanol[0.1]&Water[0.9]", 405, 1e6, Phase.Liquid)]
    [DataRow("Ethanol[0.1]&Water[0.9]", 461.4892991610753, 1028077.157751241, Phase.Gas)]
    [DataRow("Methanol[0.05]&Water[0.95]", 299.9861462413269, 6134846.063193089, Phase.Liquid)]
    [DataRow("Methane[0.9]&Ethane[0.1]", 161.6989457345705, 17519.062556012697, Phase.Gas)]
    [DataRow("Nitrogen[0.79]&Oxygen[0.21]", 110.87510748861962, 82541.2051739186, Phase.Gas)]
    [DataRow("GERG2008::Methane[0.85]&Ethane[0.1]&Nitrogen[0.05]", 65.35991125976412, 15551.186104789585, Phase.Liquid)]
    [DataRow("PR::Methane[0.7]&n-Butane[0.3]", 61.15722265809201, 752802.3527728937, Phase.Liquid)]
    [DataRow("R507A.mix", 171.93105152876547, 80393.55400613637, Phase.Liquid)]
    public void Enthalpy_and_entropy_with_a_phase_give_a_state_that_can_exist(
        string fluid, double temperature, double pressure, Phase phase) =>
        AssertFindsAgain(fluid, temperature, pressure, Property.MolarEnthalpy, Property.MolarEntropy, phase);

    /// <summary>The polynomials for the pressure of this thin gas have an extremum that the equation itself does not have.</summary>
    [TestMethod]
    [DataRow(305)]
    [DataRow(313.892)]
    [DataRow(320)]
    public void A_thin_gas_of_water_and_methanol_is_found(double temperature)
    {
        const string Fluid = "Water[0.95]&Methanol[0.05]";
        const double Pressure = 4000; // The vapour begins to condense at 4949 Pa or more.
        AssertFindsAgain(Fluid, temperature, Pressure, Property.MolarEnthalpy, Property.MolarEntropy, Phase.Gas);
        foreach (Property energy in s_energies)
        {
            AssertFindsAgain(Fluid, temperature, Pressure, Property.Temperature, energy, Phase.Gas);
        }
    }

    /// <summary>An imposed phase is never replaced by the other one.</summary>
    [TestMethod]
    [DataRow("R404A.mix", 272.25, 64189, Phase.Liquid)]
    [DataRow("R404A.mix", 263.81, 696008, Phase.Gas)]
    public void Enthalpy_and_entropy_of_the_other_phase_are_refused(string fluid, double temperature, double pressure, Phase phase)
    {
        MixtureModel mixture = Load(fluid);
        MixtureState known = mixture.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        Assert.ThrowsException<SolutionNotFoundException>(() => mixture.StateAt(
            Property.MolarEnthalpy, known[Property.MolarEnthalpy], Property.MolarEntropy, known[Property.MolarEntropy], phase));
    }

    /// <summary>
    /// The enthalpy, entropy and internal energy of a liquid also belong to a density between gas and liquid. With a cubic
    /// equation, a cold liquid is denser than most searches expect.
    /// </summary>
    [TestMethod]
    [DataRow("R507A.mix", 290.91360148078206, 2806171.160897965)]
    [DataRow("Propane[0.5]&IsoButane[0.5]", 307.6513045843227, 18334634.005584676)]
    [DataRow("CarbonDioxide[0.9]&Nitrogen[0.1]", 209.5122534305544, 39824939.554499745)]
    [DataRow("SRK::Propane[0.4]&n-Pentane[0.6]", 117.49304959707266, 14607393.995506825)]
    public void Temperature_and_an_energy_find_an_imposed_liquid(string fluid, double temperature, double pressure)
    {
        foreach (Property energy in s_energies)
        {
            AssertFindsAgain(fluid, temperature, pressure, Property.Temperature, energy, Phase.Liquid);
        }
    }

    /// <summary>
    /// Here the enthalpy of the liquid has its minimum close to the boiling point, so that two densities have the same one. The
    /// last digits decide whether the liquid counts as stable, and one existing state in fifty was refused.
    /// </summary>
    [TestMethod]
    [DataRow("R507A.mix", 274.604)]
    [DataRow("R410A.mix", 275.32)]
    public void Temperature_and_enthalpy_find_a_liquid_that_is_about_to_boil(string fluid, double middle)
    {
        const int Count = 100;
        const double Step = 1e-6; // K
        MixtureModel mixture = Load(fluid);
        for (int i = 0; i < Count; i++)
        {
            double temperature = middle + i * Step;
            MixtureState known = mixture.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);

            MixtureState state = mixture.StateAt(
                Property.Temperature, temperature, Property.MolarEnthalpy, known[Property.MolarEnthalpy]);

            EquilibriumAssert.AreClose(known.MolarDensity, state.MolarDensity, 1e-6);
        }
    }

    /// <summary>
    /// Below 277 K, the entropy of a liquid that is mostly water rises when it is compressed. So two densities have the same
    /// entropy, and the search once followed the wrong one.
    /// </summary>
    [TestMethod]
    [DataRow("Ethanol[0.001]&Water[0.999]")]
    [DataRow("Methanol[0.002]&Water[0.998]")]
    [DataRow("CarbonDioxide[0.0005]&Water[0.9995]")]
    [DataRow("Ammonia[0.002]&Water[0.998]")]
    public void Enthalpy_and_entropy_find_cold_water(string fluid)
    {
        AssertFindsAgain(fluid, 274, 5e6, Property.MolarEnthalpy, Property.MolarEntropy, phase: null);
    }

    private static void AssertFindsAgain(
        string fluid, double temperature, double pressure, Property first, Property second, Phase? phase)
    {
        MixtureModel mixture = Load(fluid);
        MixtureState known = mixture.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        MixtureState state = mixture.StateAt(first, known[first], second, known[second], phase);

        string description = $"{fluid} at {temperature} K and {pressure} Pa from {first} and {second}";
        Assert.AreEqual(temperature, state.Temperature, 1e-5 * temperature, description);
        Assert.AreEqual(known.MolarDensity, state.MolarDensity, 1e-5 * known.MolarDensity, description);
    }

    private static MixtureModel Load(string fluid) => (MixtureModel)Fluid.Load(fluid);
}
