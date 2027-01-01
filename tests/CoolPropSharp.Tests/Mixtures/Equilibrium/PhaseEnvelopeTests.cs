using CoolPropSharp.Mixtures.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>Checks <see cref="PhaseEnvelope"/>.</summary>
[TestClass]
public sealed class PhaseEnvelopeTests
{
    [TestMethod]
    [DataRow(false, 270.75566878635567, 8273009.389028561)]
    [DataRow(true, 270.7420574060314, 8289829.34260945)]
    public void The_extreme_points_are_those_of_the_original(bool isGerg, double highestTemperature, double highestPressure)
    {
        // Recorded from the CoolProp 8.1.0 DLL.
        PhaseEnvelope envelope =
            (isGerg ? SampleMixtures.LightGasOfGerg : SampleMixtures.LightGas).CalculatePhaseEnvelope();

        EquilibriumAssert.AreClose(highestTemperature, envelope.Cricondentherm.Temperature, 1e-8);
        EquilibriumAssert.AreClose(highestPressure, envelope.Cricondenbar.Pressure, 1e-8);
        Assert.IsTrue(envelope.IsClosed);
    }

    [TestMethod]
    [DataRow("Methane 0.7 Ethane 0.2 n-Propane 0.1")]
    [DataRow("CarbonDioxide 0.5 n-Butane 0.5")]
    [DataRow("Methane 0.9 n-Butane 0.1")]
    [DataRow("R32 0.3 R125 0.2 R134a 0.5")]
    [DataRow("Methane 0.6 Ethane 0.2 n-Propane 0.1 n-Butane 0.1")]
    public void Every_point_is_an_equilibrium_with_a_trace_of_the_other_phase(string mixture)
    {
        MixtureModel model = SampleMixtures.Parse(mixture);

        PhaseEnvelope envelope = model.CalculatePhaseEnvelope();

        Assert.IsTrue(envelope.IsClosed);
        Assert.IsFalse(envelope.Points[0].IsBubblePoint);
        Assert.IsTrue(envelope.Points[^1].IsBubblePoint);
        foreach (PhaseEnvelopePoint point in envelope.Points)
        {
            MixtureState whole = StateOf(model, point.Temperature, point.MolarDensity);
            MixtureState trace = StateOf(
                model.WithComposition(point.IncipientComposition), point.Temperature, point.IncipientMolarDensity);

            // The pressure of a cold liquid is a small difference of large terms.
            double Rounding(MixtureState state) => 1e-9 * state.MolarDensity * 8.314 * state.Temperature;
            Assert.AreEqual(point.Pressure, whole.Pressure, 1e-8 * point.Pressure + Rounding(whole));
            Assert.AreEqual(point.Pressure, trace.Pressure, 1e-8 * point.Pressure + Rounding(trace));
            for (int i = 0; i < model.Components.Count; i++)
            {
                EquilibriumAssert.AreClose(whole.FugacityOf(i), trace.FugacityOf(i), 1e-7);
            }
        }
    }

    [TestMethod]
    public void The_line_passes_through_the_critical_point()
    {
        CriticalPoint critical = SampleMixtures.LightGas.FindCriticalPoints().Single(point => point.IsStable);

        PhaseEnvelope envelope = SampleMixtures.LightGas.CalculatePhaseEnvelope();

        AssertPassesThrough(envelope, critical);
    }

    [TestMethod]
    public void The_points_at_a_pressure_are_exactly_the_dew_point_and_the_bubble_point()
    {
        PhaseEnvelope envelope = SampleMixtures.LightGas.CalculatePhaseEnvelope();

        IReadOnlyList<PhaseEnvelopePoint> points = envelope.FindPoints(Property.Pressure, 2e6);

        Assert.AreEqual(2, points.Count);
        foreach ((PhaseEnvelopePoint point, double quality) in points.Zip([1.0, 0.0]))
        {
            MixtureState state = SampleMixtures.LightGas.StateAt(Property.Pressure, 2e6, Property.MolarQuality, quality);
            EquilibriumAssert.AreClose(state.Temperature, point.Temperature, 1e-9);
            EquilibriumAssert.AreClose(state.MolarDensity, point.MolarDensity, 1e-8);
        }
    }

    [TestMethod]
    public void Between_critical_and_highest_temperature_there_are_two_dew_points()
    {
        // This is retrograde condensation: drops appear when the pressure rises, and disappear again.
        PhaseEnvelope envelope = SampleMixtures.LightGas.CalculatePhaseEnvelope();

        IReadOnlyList<PhaseEnvelopePoint> points = envelope.FindPoints(Property.Temperature, 265);

        Assert.AreEqual(2, points.Count);
        Assert.IsTrue(points.All(point => !point.IsBubblePoint));
        Assert.AreEqual(0, envelope.FindPoints(Property.Temperature, 300).Count);
        Assert.ThrowsException<ArgumentException>(() => envelope.FindPoints(Property.MolarEntropy, 50));
    }

    [TestMethod]
    public void The_line_of_a_van_der_Waals_mixture_passes_through_its_critical_point()
    {
        var solver = new MixtureSolver(new VanDerWaalsMixture(), new Composition(0.5, 0.2, 0.3), MixtureOptions.Default);

        PhaseEnvelope envelope = solver.CalculatePhaseEnvelope();
        CriticalPoint critical = solver.FindCriticalPoints().Single(point => point.IsStable);

        Assert.IsTrue(envelope.IsClosed);
        AssertPassesThrough(envelope, critical);
    }

    /// <summary>
    /// The critical point lies between the last dew point and the first bubble point, which are so close to each other that
    /// the line between them is straight.
    /// </summary>
    private static void AssertPassesThrough(PhaseEnvelope envelope, CriticalPoint critical)
    {
        int first = envelope.Points.TakeWhile(point => !point.IsBubblePoint).Count();
        (PhaseEnvelopePoint dew, PhaseEnvelopePoint bubble) = (envelope.Points[first - 1], envelope.Points[first]);
        double share = (critical.MolarDensity - dew.MolarDensity) / (bubble.MolarDensity - dew.MolarDensity);
        Assert.IsTrue(share is > 0 and < 1);
        double Between(double ofDew, double ofBubble) => ofDew + share * (ofBubble - ofDew);
        EquilibriumAssert.AreClose(critical.Temperature, Between(dew.Temperature, bubble.Temperature), 1e-6);
        EquilibriumAssert.AreClose(critical.Pressure, Between(dew.Pressure, bubble.Pressure), 1e-5);
    }

    private static MixtureState StateOf(MixtureModel model, double temperature, double density) =>
        model.StateAt(Property.Temperature, temperature, Property.MolarDensity, density, Phase.Gas);
}
