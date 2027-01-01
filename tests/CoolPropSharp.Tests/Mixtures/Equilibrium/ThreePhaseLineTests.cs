using System.Collections.Immutable;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// Searches that meet a condition at which three phases exist. There is nothing to be found at it, and the search should notice
/// that soon.
/// </summary>
[TestClass]
public sealed class ThreePhaseLineTests
{
    private static readonly string[] s_carbonDioxideAndWater = ["CarbonDioxide", "Water"];
    private static readonly Composition s_moreCarbonDioxide = new(0.6, 0.4);

    /// <summary>
    /// At this temperature, carbon dioxide condenses beside the liquid that is rich in water at 480014.3127 Pa. Below it, that
    /// liquid is in equilibrium with a gas, above it with liquid carbon dioxide.
    /// </summary>
    [TestMethod]
    public void The_jump_between_two_pairs_of_phases_is_noticed()
    {
        const double Temperature = 214.86396749542132;
        const double Below = 480014.30;
        const double Above = 480014.33;
        var equilibrium = new PhaseEquilibrium(MixtureFactory.EquationOf(s_carbonDioxideAndWater), s_moreCarbonDioxide);
        StableState withGas = equilibrium.Find(Temperature, Below);
        StableState withLiquid = equilibrium.Find(Temperature, Above);
        Assert.IsTrue(withLiquid.Point.Density > 10 * withGas.Point.Density);

        var line = new ThreePhaseLine();
        line.Examine(Below, withGas, difference: 1);
        Assert.IsFalse(line.Contains(480014.3127));
        line.Examine(Above, withLiquid, difference: -1);

        Assert.IsTrue(line.Contains(480014.3127));
        Assert.IsFalse(line.Contains(Below));
        Assert.IsFalse(line.Contains(Above));
    }

    /// <summary>A value close to the end of a jump may belong to two phases right beside it, so the search has to go on.</summary>
    [TestMethod]
    public void A_value_at_the_end_of_a_jump_is_not_taken_for_three_phases()
    {
        const double Temperature = 214.86396749542132;
        var equilibrium = new PhaseEquilibrium(MixtureFactory.EquationOf(s_carbonDioxideAndWater), s_moreCarbonDioxide);

        var line = new ThreePhaseLine();
        line.Examine(480014.30, equilibrium.Find(Temperature, 480014.30), difference: 1e-5);
        line.Examine(480014.33, equilibrium.Find(Temperature, 480014.33), difference: -1);

        Assert.IsFalse(line.Contains(480014.3127));
    }

    /// <summary>
    /// At 280 K and 31.863 MPa the liquid that is rich in carbon dioxide becomes denser than the one that is rich in water. From
    /// there on they are called by each other's name, but there is no third phase and no jump. A search must find states there.
    /// </summary>
    [TestMethod]
    [DataRow(Property.MolarDensity)]
    [DataRow(Property.MolarEntropy)]
    public void Two_liquids_that_change_places_are_not_taken_for_three_phases(Property property)
    {
        const double Temperature = 280;
        const double SameDensity = 31863165.675144;
        const double Beside = 3e-8;
        var equilibrium = new PhaseEquilibrium(MixtureFactory.EquationOf(s_carbonDioxideAndWater), s_moreCarbonDioxide);
        StableState below = equilibrium.Find(Temperature, SameDensity * (1 - Beside));
        StableState above = equilibrium.Find(Temperature, SameDensity * (1 + Beside));
        Assert.AreEqual(below.Pair!.Liquid.Composition[0], above.Pair!.Vapour.Composition[0], 1e-6);

        var line = new ThreePhaseLine();
        line.Examine(below.Point.Pressure, below, difference: 1);
        line.Examine(above.Point.Pressure, above, difference: -1);
        Assert.IsFalse(line.Contains(SameDensity));

        double wanted = equilibrium.Find(Temperature, SameDensity)[property];
        StableState? found = StableStateSearch.Find(
            [3e7, 3.3e7], pressure => equilibrium.TryFind(Temperature, pressure), property, wanted, tolerance: 1e-8);

        Assert.IsNotNull(found);
        EquilibriumAssert.AreClose(wanted, found[property], 1e-8);
    }
    /// <summary>
    /// The enthalpy turns back beside a pressure at which three phases exist, and has the wanted value a little further away. A
    /// search that ends at the jump misses it. The states are known from their temperature and pressure.
    /// </summary>
    [TestMethod]
    [DataRow("HEOS::Methane[0.5]&HydrogenSulfide[0.5]", 132.3022665247715, 630907.7750288533)]
    [DataRow("SRK::CarbonDioxide[0.6]&Water[0.4]", 199.97142015605763, 242731.288881628)]
    public void An_enthalpy_beside_three_phases_is_found(string fluid, double temperature, double pressure)
    {
        var mixture = (MixtureModel)Fluid.Load(fluid);
        MixtureState known = mixture.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        MixtureState state = mixture.StateAt(
            Property.Temperature, temperature, Property.MolarEnthalpy, known[Property.MolarEnthalpy]);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.AreClose(pressure, state.Pressure, 1e-8);
    }

    /// <summary>
    /// An almost pure fluid boils within a range of pressures that is just as narrow. All states in it have two phases, and a
    /// search must be able to find them.
    /// </summary>
    [TestMethod]
    public void The_narrow_range_in_which_an_almost_pure_fluid_boils_is_no_jump()
    {
        const double Temperature = 150;
        var quality = new QualityFlash(MixtureFactory.EquationOf(["Methane", "Ethane"]), new Composition(1 - 1e-9, 1e-9));
        PhasePair gas = quality.AtTemperature(Temperature, 0.99);
        PhasePair liquid = quality.AtTemperature(Temperature, 0.01);
        Assert.AreEqual(1, gas.Pressure / liquid.Pressure, 5e-8);

        var line = new ThreePhaseLine();
        line.Examine(gas.Pressure, new StableState(gas), difference: 1);
        line.Examine(liquid.Pressure, new StableState(liquid), difference: -1);

        Assert.IsFalse(line.Contains((gas.Pressure + liquid.Pressure) / 2));
    }

    /// <summary>
    /// On the way to this state, the search passes temperatures at which three phases have the wanted entropy. It took 30 seconds
    /// when it closed in on each of these jumps to the last digit, twice, and went on to 3000 K after it had passed the root of a
    /// rising function. The number of compositions that it asks for does not depend on the computer.
    /// </summary>
    [TestMethod]
    public void Enthalpy_and_entropy_do_not_take_long_beside_three_phases()
    {
        const double Temperature = 220;
        const double Pressure = 2e7;
        const int MostCompositions = 300_000; // It was 406013.
        var equation = new CountingEquation(MixtureFactory.EquationOf(s_carbonDioxideAndWater));
        StableState known = new PhaseEquilibrium(equation, s_moreCarbonDioxide).Find(Temperature, Pressure);

        StableState state = new TwoPropertyFlash(equation, s_moreCarbonDioxide, UniformFlash.Create(equation, s_moreCarbonDioxide)).Find(
            Property.MolarEntropy, known[Property.MolarEntropy], Property.MolarEnthalpy, known[Property.MolarEnthalpy]);

        EquilibriumAssert.AreClose(Temperature, state.Point.Temperature, 1e-9);
        EquilibriumAssert.AreClose(Pressure, state.Point.Pressure, 1e-6);
        Assert.IsTrue(equation.Compositions < MostCompositions, $"{equation.Compositions} compositions");
    }

    /// <summary>Counts how often a solver asks for another composition, which is a measure of its work.</summary>
    private sealed class CountingEquation(IMixtureEquation equation) : IMixtureEquation
    {
        public int Compositions { get; private set; }

        public ImmutableArray<MixtureComponent> Components => equation.Components;

        public IMixtureAtComposition At(Composition composition)
        {
            Compositions++;
            return equation.At(composition);
        }

        public IMixtureEquation Among(IReadOnlyList<int> components) => equation.Among(components);
    }
}
