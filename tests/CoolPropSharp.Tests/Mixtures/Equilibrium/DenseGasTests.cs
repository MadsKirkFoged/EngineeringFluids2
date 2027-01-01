using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// A gas above its critical temperature can be as dense as a liquid. It is still a gas for an imposed phase, with every pair of
/// properties. Once, internal energy with entropy or enthalpy only accepted thin gases.
/// </summary>
[TestClass]
public class DenseGasTests
{
    private static readonly string[] s_methane = ["Methane"];
    private static readonly string[] s_naturalGas = ["Methane", "Ethane", "Nitrogen"];

    private static IEnumerable<object[]> Gases =>
    [
        [Aga8DetailModel.Create(s_methane, new Composition(1)), 300.0, 25e6],
        [Aga8DetailModel.Create(s_naturalGas, new Composition(0.9, 0.07, 0.03)), 300.0, 20e6],
        [Fluid.Load("GERG2008::Methane[0.9]&Ethane[0.07]&Nitrogen[0.03]"), 300.0, 25e6],
        [Fluid.Load("Methane[0.9]&Ethane[0.1]"), 300.0, 25e6],
        [Fluid.Load("SRK::Methane[0.9]&Ethane[0.1]"), 300.0, 25e6],
        [Fluid.Load("PR::Methane[0.9]&Ethane[0.1]"), 300.0, 25e6],
    ];

    [TestMethod]
    [DynamicData(nameof(Gases))]
    public void A_dense_gas_is_found_from_every_pair_if_the_phase_is_imposed(
        MixtureModel mixture, double temperature, double pressure)
    {
        const Property P = Property.Pressure;
        const Property D = Property.MolarDensity;
        const Property H = Property.MolarEnthalpy;
        const Property S = Property.MolarEntropy;
        const Property U = Property.MolarInternalEnergy;
        MixtureState known = mixture.StateAt(Property.Temperature, temperature, P, pressure, Phase.Gas);
        foreach ((Property first, Property second) in new[]
            { (S, U), (H, U), (H, S), (D, U), (D, H), (D, S), (P, D), (P, H), (P, S), (P, U) })
        {
            foreach (Phase phase in new[] { Phase.Gas, Phase.SupercriticalGas, Phase.Supercritical })
            {
                MixtureState found = mixture.StateAt(first, known[first], second, known[second], phase);

                string where = $"{mixture.Name} from {first} and {second} as {phase}";
                Assert.AreEqual(temperature, found.Temperature, 1e-8 * temperature, where);
                Assert.AreEqual(pressure, found.Pressure, 1e-6 * pressure, where);
            }
        }
    }

    /// <summary>A very thin gas of about 18 K has the same entropy and internal energy.</summary>
    [TestMethod]
    public void A_supercritical_liquid_is_the_densest_state()
    {
        const Property S = Property.MolarEntropy;
        const Property U = Property.MolarInternalEnergy;
        var mixture = (MixtureModel)Fluid.Load("SRK::Helium[0.125]&IsoButane[0.875]");
        MixtureState known = mixture.StateAt(Property.Temperature, 302.64, Property.Pressure, 27.2e6, Phase.Liquid);

        MixtureState found = mixture.StateAt(S, known[S], U, known[U], Phase.SupercriticalLiquid);

        Assert.AreEqual(302.64, found.Temperature, 1e-5);
    }
}
