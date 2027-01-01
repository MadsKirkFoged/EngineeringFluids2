using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>Tests the choice of the zero of enthalpy and entropy for mixtures.</summary>
[TestClass]
public sealed class MixtureReferenceStateTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property Q = Property.MolarQuality;

    /// <summary>One mixture for each kind of model.</summary>
    private const string Blend = "R454C.mix";
    private const string Solution = "Ammonia[0.4]&Water[0.6]";
    private const string Gerg = "GERG2008::Propane[0.6]&n-Butane[0.4]";
    private const string Cubic = "PR::R32[0.5]&R134a[0.5]";

    [TestMethod]
    [DataRow(Blend, "IIR", T, 273.15, 200_000, 1_000)]
    [DataRow(Blend, "ASHRAE", T, 233.15, 0, 0)]
    [DataRow(Blend, "NBP", P, 101_325, 0, 0)]
    [DataRow(Solution, "IIR", T, 273.15, 200_000, 1_000)]
    [DataRow(Solution, "NBP", P, 101_325, 0, 0)]
    [DataRow(Gerg, "IIR", T, 273.15, 200_000, 1_000)]
    [DataRow(Gerg, "ASHRAE", T, 233.15, 0, 0)]
    [DataRow(Cubic, "IIR", T, 273.15, 200_000, 1_000)]
    [DataRow("SRK::Propane", "NBP", P, 101_325, 0, 0)]
    public void The_boiling_liquid_gets_the_agreed_values(
        string fluid, string name, Property property, double value, double enthalpy, double entropy)
    {
        ReferenceState[] all = [ReferenceState.Iir, ReferenceState.Ashrae, ReferenceState.NormalBoilingPoint];
        ReferenceState reference = all.Single(candidate => candidate.Name == name);

        MixtureState liquid = Load(fluid).WithReferenceState(reference).StateAt(property, value, Q, 0);

        Assert.AreEqual(enthalpy, liquid.MassEnthalpy, 1e-6);
        Assert.AreEqual(entropy, liquid.MassEntropy, 1e-8);
    }

    [TestMethod]
    [DataRow(Blend)]
    [DataRow(Solution)]
    [DataRow(Gerg)]
    [DataRow(Cubic)]
    public void Any_state_can_be_the_reference(string fluid)
    {
        MixtureModel original = Load(fluid);
        double density = original.StateAt(T, 320, P, 1e5).MolarDensity;

        MixtureState state = original.WithReferenceState(ReferenceState.Custom(320, density, 1234, 5.6))
            .StateAt(T, 320, Property.MolarDensity, density);

        AssertAreClose(1234, state[Property.MolarEnthalpy], 1e-8);
        AssertAreClose(5.6, state[Property.MolarEntropy], 1e-9);
    }

    /// <summary>
    /// In J/kg all phases and all compositions move by the same amount. All other properties, and the pair of temperature and
    /// pressure for a new enthalpy, stay the same.
    /// </summary>
    [TestMethod]
    [DataRow(Blend, 280.0, 6.5e5)]
    [DataRow(Solution, 380.0, 1e6)]
    [DataRow(Gerg, 300.0, 5e5)]
    [DataRow(Cubic, 280.0, 6e5)]
    public void Only_the_zero_of_energies_changes_and_it_is_the_same_for_both_phases(
        string fluid, double temperature, double pressure)
    {
        MixtureModel original = Load(fluid);
        MixtureModel changed = original.WithReferenceState(ReferenceState.NormalBoilingPoint);
        MixtureState before = original.StateAt(T, temperature, P, pressure);

        MixtureState after = changed.StateAt(T, temperature, P, pressure);

        Assert.AreEqual(Phase.TwoPhase, after.Phase);
        Assert.AreEqual(before.MolarDensity, after.MolarDensity);
        Assert.AreEqual(before.VapourQuality, after.VapourQuality);
        AssertAreClose(before.Liquid!.MassIsobaricHeatCapacity, after.Liquid!.MassIsobaricHeatCapacity, 1e-12);
        AssertAreClose(before.Vapour!.SpeedOfSound, after.Vapour!.SpeedOfSound, 1e-12);
        double enthalpy = after.MassEnthalpy - before.MassEnthalpy;
        double entropy = after.MassEntropy - before.MassEntropy;
        Assert.IsTrue(Math.Abs(enthalpy) > 1000);
        foreach ((MixtureState old, MixtureState moved) in new[] { (before.Liquid, after.Liquid), (before.Vapour, after.Vapour) })
        {
            AssertAreClose(enthalpy, moved.MassEnthalpy - old.MassEnthalpy, 1e-9);
            AssertAreClose(entropy, moved.MassEntropy - old.MassEntropy, 1e-9);
            AssertAreClose(enthalpy, moved.MassInternalEnergy - old.MassInternalEnergy, 1e-9);
        }

        AssertAreClose(temperature, changed.StateAt(P, pressure, Property.MassEnthalpy, after.MassEnthalpy).Temperature, 1e-9);
    }

    [TestMethod]
    [DataRow(Blend)]
    [DataRow(Solution)]
    [DataRow(Gerg)]
    [DataRow(Cubic)]
    public void Another_composition_keeps_the_change_per_kilogram(string fluid)
    {
        MixtureModel original = Load(fluid);
        MixtureModel changed = original.WithReferenceState(ReferenceState.NormalBoilingPoint);
        double Change(Composition composition) =>
            changed.WithComposition(composition).StateAt(T, 450, P, 1e5).MassEnthalpy
            - original.WithComposition(composition).StateAt(T, 450, P, 1e5).MassEnthalpy;

        AssertAreClose(Change(original.Composition), Change(new Composition(0.2, 0.8)), 1e-9);
        AssertAreClose(Change(original.Composition), Change(new Composition(1, 0)), 1e-9);
    }

    [TestMethod]
    [DataRow(Blend)]
    [DataRow(Solution)]
    [DataRow(Gerg)]
    [DataRow(Cubic)]
    public void Later_changes_replace_earlier_ones_and_the_first_model_stays_as_it_is(string fluid)
    {
        MixtureModel original = Load(fluid);
        double Enthalpy(MixtureModel model) => model.StateAt(T, 400, P, 1e5).MassEnthalpy;
        double before = Enthalpy(original);

        MixtureModel first = original.WithReferenceState(ReferenceState.NormalBoilingPoint);
        MixtureModel second = first.WithReferenceState(ReferenceState.Iir);
        MixtureModel back = second.WithReferenceState(ReferenceState.Default);

        AssertAreClose(Enthalpy(original.WithReferenceState(ReferenceState.Iir)), Enthalpy(second), 1e-9);
        Assert.AreEqual(before, Enthalpy(back));
        Assert.AreEqual(before, Enthalpy(original));
    }

    /// <summary>The chemical potentials, weighted with the fractions, are the Gibbs energy with any zero.</summary>
    [TestMethod]
    [DataRow(Blend)]
    [DataRow(Solution)]
    [DataRow(Gerg)]
    [DataRow(Cubic)]
    public void Chemical_potentials_and_excess_properties_agree_with_the_new_zero(string fluid)
    {
        MixtureModel original = Load(fluid);

        MixtureState before = original.StateAt(T, 480, P, 2e5);
        MixtureState after = original.WithReferenceState(ReferenceState.NormalBoilingPoint).StateAt(T, 480, P, 2e5);

        double sum = Enumerable.Range(0, 2).Sum(i => original.Composition[i] * after.ChemicalPotentialOf(i));
        AssertAreClose(after[Property.MolarGibbsEnergy], sum, 1e-9);
        ExcessProperties expected = before.CalculateExcessProperties();
        ExcessProperties actual = after.CalculateExcessProperties();
        Assert.AreEqual(expected.MolarEnthalpy, actual.MolarEnthalpy, 1e-7);
        Assert.AreEqual(expected.MolarEntropy, actual.MolarEntropy, 1e-9);
    }

    [TestMethod]
    public void An_impossible_reference_state_is_refused_with_a_reason()
    {
        var naturalGas = (MixtureModel)Fluid.Load("Methane[0.9]&Ethane[0.1]");
        var error = Assert.ThrowsException<OutOfRangeException>(() => naturalGas.WithReferenceState(ReferenceState.Iir));
        StringAssert.Contains(error.Message, "273.15");

        MixtureModel mostlyWater = Load("Ammonia[0.01]&Water[0.99]");
        error = Assert.ThrowsException<OutOfRangeException>(() => mostlyWater.WithReferenceState(ReferenceState.Ashrae));
        StringAssert.Contains(error.Message, "ASHRAE");

        MixtureModel withoutEnthalpy = Load("PCSAFT::PROPANE");
        Assert.ThrowsException<PropertyNotAvailableException>(() => withoutEnthalpy.WithReferenceState(ReferenceState.Ashrae));
    }

    [TestMethod]
    public void The_one_line_functions_can_change_one_mixture()
    {
        // No other test uses this composition, because the change is one for the whole process.
        const string Mixture = "R32[0.51]&R125[0.49]";
        const string OtherOne = "R32[0.52]&R125[0.48]";
        double Enthalpy(string fluid) => CoolProp.PropsSI("H", "T", 273.15, "Q", 0, fluid);
        (double before, double other) = (Enthalpy(Mixture), Enthalpy(OtherOne));
        try
        {
            CoolProp.SetReferenceState(Mixture, "ASHRAE");

            Assert.AreEqual(0, CoolProp.PropsSI("H", "T", 233.15, "Q", 0, Mixture), 1e-6);
            Assert.AreEqual(0, CoolProp.PropsSI("S", "T", 233.15, "Q", 0, "HEOS::" + Mixture), 1e-8);
            Assert.AreEqual(0, CoolProp.PropsSI("H", "T", 233.15, "Q", 0, "R125[0.49]&R32[0.51]"), 1e-6);
            Assert.AreEqual(other, Enthalpy(OtherOne));
            Assert.AreNotEqual(before, Enthalpy(Mixture));
        }
        finally
        {
            CoolProp.SetReferenceState(Mixture, "DEF");
        }

        Assert.AreEqual(before, Enthalpy(Mixture));
        Assert.ThrowsException<OutOfRangeException>(() => CoolProp.SetReferenceState("Methane[0.9]&Ethane[0.1]", "IIR"));
    }

    private static MixtureModel Load(string fluid) => (MixtureModel)Fluid.Load(fluid);
}
