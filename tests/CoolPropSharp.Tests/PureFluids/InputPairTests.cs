using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>Describes the same state with every pair of inputs.</summary>
[TestClass]
public class InputPairTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property Rho = Property.MolarDensity;
    private const Property H = Property.MolarEnthalpy;
    private const Property S = Property.MolarEntropy;
    private const Property U = Property.MolarInternalEnergy;
    private const Property Q = Property.MolarQuality;

    private static readonly (Property, Property)[] s_pairs =
        [(T, Rho), (T, H), (T, S), (T, U), (P, Rho), (P, H), (P, S), (P, U), (Rho, H), (Rho, S), (Rho, U), (H, S)];

    /// <summary>T,H and T,U are left out here: a liquid can have the same enthalpy at two pressures.</summary>
    private static readonly (Property, Property)[] s_uniquePairs =
        [.. s_pairs.Where(pair => pair is not (T, H) and not (T, U))];

    [TestMethod]
    [DataRow("Water", 300, 1e5, DisplayName = "liquid water")]
    [DataRow("Water", 500, 1e5, DisplayName = "steam")]
    [DataRow("Water", 700, 3e7, DisplayName = "supercritical water")]
    [DataRow("R134a", 250, 2e6, DisplayName = "liquid R134a")]
    [DataRow("R134a", 300, 2e5, DisplayName = "gaseous R134a")]
    [DataRow("CarbonDioxide", 305, 1e7, DisplayName = "supercritical carbon dioxide")]
    [DataRow("CarbonDioxide", 290, 1e7, DisplayName = "carbon dioxide under supercritical pressure")]
    [DataRow("Nitrogen", 300, 1e5, DisplayName = "nitrogen")]
    [DataRow("Air", 300, 1e5, DisplayName = "air")]
    [DataRow("R410A", 250, 3e6, DisplayName = "liquid R410A")]
    public void Every_pair_of_inputs_leads_to_the_same_single_phase(string fluid, double temperature, double pressure)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        PureFluidState state = model.StateAt(T, temperature, P, pressure);

        foreach ((Property first, Property second) in s_uniquePairs)
        {
            PureFluidState again = model.StateAt(first, state[first], second, state[second]);

            AssertAreClose(temperature, again.Temperature, 1e-8, $"T from {first}, {second}");
            AssertAreClose(state.MolarDensity, again.MolarDensity, 1e-8, $"rho from {first}, {second}");
            Assert.AreEqual(state.Phase, again.Phase, $"phase from {first}, {second}");
            Assert.IsNull(again.VapourQuality);
        }
    }

    [TestMethod]
    [DataRow("Water", 0.3)]
    [DataRow("Water", 0.999)]
    [DataRow("n-Propane", 0.01)]
    [DataRow("Air", 0.5)]
    [DataRow("R404A", 0.3)]
    [DataRow("R407C", 0.8)]
    public void Every_pair_of_inputs_leads_to_the_same_mixture_of_liquid_and_vapour(string fluid, double quality)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        double pressure = 0.2 * model.Constant(Property.CriticalPressure);
        PureFluidState state = model.StateAt(P, pressure, Q, quality);

        foreach ((Property first, Property second) in s_pairs)
        {
            PureFluidState again = model.StateAt(first, state[first], second, state[second]);

            Assert.AreEqual(Phase.TwoPhase, again.Phase, $"phase from {first}, {second}");
            AssertAreClose(state.Temperature, again.Temperature, 1e-8, $"T from {first}, {second}");
            AssertAreClose(quality, again.VapourQuality!.Value, 1e-6, $"Q from {first}, {second}");
        }
    }

    [TestMethod]
    [DataRow(Property.MolarDensity)]
    [DataRow(Property.MolarEntropy)]
    [DataRow(Property.MolarInternalEnergy)]
    public void A_saturated_vapour_is_found_from_its_quality_and_another_property(Property property)
    {
        PureFluidModel propane = Fluid.LoadPure("n-Propane");
        PureFluidState vapour = propane.StateAt(T, 200, Q, 1);

        PureFluidState again = propane.StateAt(property, vapour[property], Q, 1);

        AssertAreClose(200, again.Temperature, 1e-9);
    }

    [TestMethod]
    public void A_guess_selects_one_of_two_saturated_states()
    {
        // The enthalpy of saturated steam is highest near 508 K, so most values occur at two temperatures.
        PureFluidModel water = Fluid.LoadPure("Water");
        double enthalpy = water.StateAt(T, 450, Q, 1)[H];

        var error = Assert.ThrowsException<AmbiguousStateException>(() => water.StateAt(H, enthalpy, Q, 1));
        StringAssert.Contains(error.Message, "guess");

        PureFluidState colder = water.StateNear(new StartingGuess(Temperature: 440), H, enthalpy, Q, 1);
        PureFluidState hotter = water.StateNear(new StartingGuess(Temperature: 560), H, enthalpy, Q, 1);
        AssertAreClose(450, colder.Temperature, 1e-9);
        Assert.IsTrue(hotter.Temperature > 520);
        AssertAreClose(enthalpy, hotter[H], 1e-10);
    }

    [TestMethod]
    [DataRow("Water")]
    [DataRow("R134a")]
    [DataRow("Ammonia")]
    public void The_coldest_saturated_vapour_is_found_beside_a_hotter_one_with_the_same_enthalpy(string fluid)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        double triple = model.Constant(Property.TriplePointTemperature);
        double enthalpy = model.StateAt(T, triple, Q, 1)[H];

        PureFluidState again = model.StateNear(new StartingGuess(Temperature: triple), H, enthalpy, Q, 1);

        AssertAreClose(triple, again.Temperature, 1e-9);
    }

    [TestMethod]
    public void A_guess_for_the_density_does_not_change_the_result()
    {
        PureFluidModel water = Fluid.LoadPure("Water");
        PureFluidState expected = water.StateAt(T, 300, P, 1e5);

        PureFluidState actual = water.StateNear(new StartingGuess(MolarDensity: 55_000), T, 300, P, 1e5);

        AssertAreClose(expected.MolarDensity, actual.MolarDensity, 1e-12);
    }

    [TestMethod]
    public void Inputs_per_kilogram_and_per_mole_are_equivalent()
    {
        PureFluidModel water = Fluid.LoadPure("Water");
        PureFluidState state = water.StateAt(T, 350, P, 1e6);

        PureFluidState perMole = water.StateAt(P, 1e6, H, state[H]);
        PureFluidState perKilogram = water.StateAt(Property.MassEnthalpy, state.MassEnthalpy, P, 1e6);

        AssertAreClose(perMole.Temperature, perKilogram.Temperature, 1e-13);
    }

    [TestMethod]
    public void A_pair_that_does_not_determine_the_state_is_refused()
    {
        PureFluidModel water = Fluid.LoadPure("Water");

        Assert.ThrowsException<UnsupportedInputException>(() => water.StateAt(H, 1000, U, 1000));
        Assert.ThrowsException<UnsupportedInputException>(() => water.StateAt(T, 300, T, 300));
    }

    [TestMethod]
    public void Values_out_of_reach_are_refused()
    {
        PureFluidModel water = Fluid.LoadPure("Water");

        Assert.ThrowsException<OutOfRangeException>(() => water.StateAt(P, 1e5, H, -1e6));
        Assert.ThrowsException<OutOfRangeException>(() => water.StateAt(P, 1e5, H, 1e9));
        Assert.ThrowsException<OutOfRangeException>(() => water.StateAt(H, 1e9, S, 0));
        Assert.ThrowsException<OutOfRangeException>(() => water.StateAt(T, 700, Q, 0));
    }
}
