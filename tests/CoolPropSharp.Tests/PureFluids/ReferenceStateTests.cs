using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>Tests the choice of the zero of enthalpy and entropy.</summary>
[TestClass]
public class ReferenceStateTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property Q = Property.MolarQuality;

    [TestMethod]
    [DataRow("IIR", T, 273.15, 200_000, 1_000)]
    [DataRow("ASHRAE", T, 233.15, 0, 0)]
    [DataRow("NBP", P, 101_325, 0, 0)]
    public void The_saturated_liquid_gets_the_agreed_values(
        string name, Property property, double value, double enthalpy, double entropy)
    {
        ReferenceState[] all = [ReferenceState.Iir, ReferenceState.Ashrae, ReferenceState.NormalBoilingPoint];
        ReferenceState reference = all.Single(candidate => candidate.Name == name);

        PureFluidState liquid = Fluid.LoadPure("R134a").WithReferenceState(reference).StateAt(property, value, Q, 0);

        Assert.AreEqual(enthalpy, liquid.MassEnthalpy, 1e-7);
        Assert.AreEqual(entropy, liquid.MassEntropy, 1e-9);
    }

    [TestMethod]
    public void Any_state_can_be_the_reference()
    {
        PureFluidModel water = Fluid.LoadPure("Water").WithReferenceState(ReferenceState.Custom(500, 200, 1234, 5.6));

        PureFluidState state = water.StateAt(T, 500, Property.MolarDensity, 200);

        AssertAreClose(1234, state[Property.MolarEnthalpy], 1e-10);
        AssertAreClose(5.6, state[Property.MolarEntropy], 1e-12);
    }

    [TestMethod]
    public void Only_the_zero_of_energies_changes_and_the_first_model_stays_as_it_is()
    {
        PureFluidModel original = Fluid.LoadPure("n-Propane");
        double enthalpy = original.StateAt(T, 300, P, 1e5).MassEnthalpy;
        PureFluidModel changed = original.WithReferenceState(ReferenceState.NormalBoilingPoint);

        PureFluidState a = original.StateAt(T, 300, P, 1e5);
        PureFluidState b = changed.StateAt(T, 300, P, 1e5);

        Assert.AreEqual(enthalpy, a.MassEnthalpy);
        Assert.AreNotEqual(a.MassEnthalpy, b.MassEnthalpy);
        Assert.AreEqual(a.MolarDensity, b.MolarDensity);
        AssertAreClose(a.MassIsobaricHeatCapacity, b.MassIsobaricHeatCapacity, 1e-14);
        AssertAreClose(a.SpeedOfSound, b.SpeedOfSound, 1e-14);

        // Values of the original: docs/behaviour/05-high-level-api.md, B3.
        Assert.AreEqual(633496.262, a.MassEnthalpy, 1e-3);
        Assert.AreEqual(533139.969, b.MassEnthalpy, 1e-3);
    }

    [TestMethod]
    public void Later_changes_replace_earlier_ones()
    {
        PureFluidModel propane = Fluid.LoadPure("n-Propane");
        double Enthalpy(PureFluidModel model) => model.StateAt(T, 300, P, 1e5).MassEnthalpy;

        PureFluidModel iir = propane.WithReferenceState(ReferenceState.Iir);
        PureFluidModel first = propane.WithReferenceState(ReferenceState.Ashrae).WithReferenceState(ReferenceState.Iir);
        PureFluidModel back = first.WithReferenceState(ReferenceState.Default);

        AssertAreClose(Enthalpy(iir), Enthalpy(first), 1e-12);
        Assert.AreEqual(Enthalpy(propane), Enthalpy(back));
    }

    [TestMethod]
    public void A_reference_below_the_triple_point_is_refused()
    {
        PureFluidModel water = Fluid.LoadPure("Water");

        var error = Assert.ThrowsException<OutOfRangeException>(() => water.WithReferenceState(ReferenceState.Ashrae));

        StringAssert.Contains(error.Message, "273.16");
    }

    [TestMethod]
    [DataRow(double.NaN, 0)]
    [DataRow(0, double.PositiveInfinity)]
    public void An_enthalpy_or_entropy_that_is_not_finite_is_refused(double enthalpy, double entropy) =>
        Assert.ThrowsException<OutOfRangeException>(() => ReferenceState.Custom(300, 100, enthalpy, entropy));
}
