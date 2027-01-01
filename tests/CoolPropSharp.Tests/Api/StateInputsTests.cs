using CoolPropSharp.Api;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Api;

[TestClass]
public class StateInputsTests
{
    [TestMethod]
    [DataRow("T", "P")]
    [DataRow("Q", "T")]
    [DataRow("P", "Qmass")]
    [DataRow("H", "P")]
    [DataRow("Hmass", "Smass")]
    [DataRow("Dmolar", "Umolar")]
    [DataRow("H", "T")]
    [DataRow("Smass", "Qmass")]
    public void A_usable_pair_is_accepted_in_both_orders(string one, string other)
    {
        Assert.IsTrue(StateInputs.Parse(one, other).CanDefineState);
        Assert.IsTrue(StateInputs.Parse(other, one).CanDefineState);
    }

    [TestMethod]
    [DataRow("T", "T", DisplayName = "the same property twice")]
    [DataRow("Hmass", "Smolar", DisplayName = "mass basis with molar basis")]
    [DataRow("Dmolar", "Dmass", DisplayName = "density twice")]
    [DataRow("Q", "Qmass", DisplayName = "quality twice")]
    [DataRow("Tau", "Delta", DisplayName = "reduced variables")]
    [DataRow("T", "viscosity", DisplayName = "an output-only property")]
    [DataRow("", "", DisplayName = "no names")]
    public void Other_pairs_cannot_define_a_state(string one, string other)
    {
        Assert.IsFalse(StateInputs.Parse(one, other).CanDefineState);
    }

    /// <summary>
    /// The original has 43 input pairs. Two more are possible here, on both bases: enthalpy with internal energy, and internal
    /// energy with both kinds of vapour quality.
    /// </summary>
    [TestMethod]
    public void There_are_six_pairs_more_than_in_the_original()
    {
        Property[] all = Enum.GetValues<Property>();

        int count = all.Sum(first => all.Count(second => first < second && InputPairs.CanDefineState(first, second)));

        Assert.AreEqual(43 + 6, count);
    }

    [TestMethod]
    [DataRow("T|liquid", "P", Phase.Liquid)]
    [DataRow("T", "P|phase_gas", Phase.Gas)]
    [DataRow("T|iphase_supercritical_gas", "P", Phase.SupercriticalGas)]
    [DataRow("T|twophase", "P", Phase.TwoPhase)]
    public void A_phase_hint_reaches_the_model(string one, string other, Phase expected)
    {
        var gas = new FakeGas();

        StateInputs.Parse(one, other).FindState(gas, 300, 1e5);

        Assert.AreEqual(expected, gas.LastImposedPhase);
    }

    [TestMethod]
    [DataRow("T")]
    [DataRow("T|not_imposed")]
    public void Without_a_phase_hint_the_model_finds_the_phase_itself(string name)
    {
        var gas = new FakeGas();

        StateInputs.Parse(name, "P").FindState(gas, 300, 1e5);

        Assert.IsNull(gas.LastImposedPhase);
    }

    [TestMethod]
    [DataRow("T|steam", "P", DisplayName = "unknown phase")]
    [DataRow("T|GAS", "P", DisplayName = "wrong case")]
    [DataRow("T|", "P", DisplayName = "empty phase")]
    [DataRow("T|phase_phase_gas", "P", DisplayName = "prefix twice")]
    [DataRow("T|gas|gas", "P", DisplayName = "two hints in one name")]
    [DataRow("T|gas", "P|gas", DisplayName = "hints in both names")]
    public void A_wrong_phase_hint_is_refused(string one, string other)
    {
        Assert.ThrowsException<UnsupportedInputException>(() => StateInputs.Parse(one, other));
    }
}
