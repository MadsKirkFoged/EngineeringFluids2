using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// Checks that cubic equations find their phase equilibria with the same code. The numbers are recorded from the CoolProp
/// 8.1.0 DLL.
/// </summary>
[TestClass]
public sealed class CubicEquilibriumTests
{
    private static readonly CubicModel s_pengRobinson = Create(
        CubicEquation.PengRobinson, ["Methane", "Ethane"], new Composition(0.5, 0.5));

    private static readonly CubicModel s_soave = Create(
        CubicEquation.SoaveRedlichKwong, ["Methane", "Ethane", "n-Propane"], new Composition(0.7, 0.2, 0.1));

    [TestMethod]
    [DataRow(0.0, 2640433.3235877715)]
    [DataRow(0.5, 1145446.322703979)]
    [DataRow(1.0, 439979.3936086692)]
    public void The_pressure_of_a_boiling_mixture_is_that_of_the_original(double quality, double pressure)
    {
        MixtureState state = s_pengRobinson.StateAt(Property.Temperature, 200, Property.MolarQuality, quality);

        EquilibriumAssert.AreClose(pressure, state.Pressure, 2e-7);
        EquilibriumAssert.IsEquilibrium(state);
    }

    [TestMethod]
    public void Three_components_split_as_in_the_original()
    {
        MixtureState state = s_soave.StateAt(Property.Temperature, 220, Property.Pressure, 2e6);

        Assert.AreEqual(0.7654868935640478, state.VapourQuality!.Value, 1e-7);
        EquilibriumAssert.AreClose(1624.0977674825424, state.MolarDensity, 1e-7);
        EquilibriumAssert.IsEquilibrium(state);
    }

    [TestMethod]
    [DataRow(Property.Pressure, Property.MolarEnthalpy)]
    [DataRow(Property.MolarDensity, Property.MolarEntropy)]
    [DataRow(Property.MolarEnthalpy, Property.MolarEntropy)]
    [DataRow(Property.Pressure, Property.MassQuality)]
    public void Other_pairs_of_properties_lead_back_to_the_same_state(Property first, Property second)
    {
        MixtureState known = s_soave.StateAt(Property.Temperature, 220, Property.Pressure, 2e6);

        MixtureState state = s_soave.StateAt(first, known[first], second, known[second]);

        EquilibriumAssert.AreClose(220, state.Temperature, 1e-8);
        EquilibriumAssert.AreClose(known.MolarDensity, state.MolarDensity, 1e-7);
    }

    [TestMethod]
    public void The_envelope_passes_through_the_critical_point()
    {
        CriticalPoint critical = s_pengRobinson.FindCriticalPoints().Single();
        PhaseEnvelope envelope = s_pengRobinson.CalculatePhaseEnvelope();

        PhaseEnvelopePoint closest = envelope.Points.MinBy(
            point => Math.Abs(point.MolarDensity / critical.MolarDensity - 1))!;

        Assert.IsTrue(critical.IsStable);
        Assert.IsTrue(envelope.IsClosed);
        EquilibriumAssert.AreClose(critical.Temperature, closest.Temperature, 1e-3);
        EquilibriumAssert.AreClose(critical.Pressure, closest.Pressure, 1e-3);
    }

    private static CubicModel Create(CubicEquation equation, string[] fluids, Composition composition) =>
        CubicModel.Create(equation, [.. fluids.Select(CubicFluid.Find)], composition);
}
