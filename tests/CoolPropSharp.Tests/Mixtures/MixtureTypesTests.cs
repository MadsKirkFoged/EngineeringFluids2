using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

[TestClass]
public sealed class MixtureTypesTests
{
    [TestMethod]
    public void The_envelope_knows_its_extreme_points()
    {
        PhaseEnvelopePoint dew = Point(200, 1e5, density: 60, incipientDensity: 18_000);
        PhaseEnvelopePoint hottest = Point(270, 6e6, density: 5_000, incipientDensity: 9_000);
        PhaseEnvelopePoint highest = Point(260, 7e6, density: 9_000, incipientDensity: 8_000);
        PhaseEnvelopePoint bubble = Point(150, 1e5, density: 20_000, incipientDensity: 80);

        var envelope = new PhaseEnvelope([dew, hottest, highest, bubble], isClosed: true, (_, _, _) => dew);

        Assert.AreSame(hottest, envelope.Cricondentherm);
        Assert.AreSame(highest, envelope.Cricondenbar);
    }

    [TestMethod]
    public void An_interaction_reversed_twice_is_the_same_again()
    {
        var interaction = new BinaryInteraction
        {
            TemperatureBeta = 0.5,
            TemperatureGamma = 1.1,
            VolumeBeta = 4,
            VolumeGamma = 0.9,
            DepartureFactor = 0.3,
        };

        BinaryInteraction reversed = interaction.Reversed();

        Assert.AreEqual(2, reversed.TemperatureBeta);
        Assert.AreEqual(0.25, reversed.VolumeBeta);
        Assert.AreEqual(1.1, reversed.TemperatureGamma);
        Assert.AreEqual(interaction, reversed.Reversed());
    }

    [TestMethod]
    public void Volumes_of_liquid_and_vapour_add_up()
    {
        // 0.25 mol of vapour with 1/100 m3/mol and 0.75 mol of liquid with 1/300 m3/mol fill 0.005 m3.
        var boiling = new BoilingMixture(
            new MixturePhase(new Composition(0.2, 0.8), new PhasePoint(200, 1e6, 300)),
            new MixturePhase(new Composition(0.8, 0.2), new PhasePoint(200, 1e6, 100)),
            Quality: 0.25);

        MixtureFlashResult result = MixtureFlashResult.TwoPhase(boiling);

        Assert.AreEqual(200, result.Overall.Density, 1e-12);
        Assert.AreEqual(Phase.TwoPhase, result.Phase);
    }

    private static PhaseEnvelopePoint Point(
        double temperature, double pressure, double density, double incipientDensity) =>
        new(temperature, pressure, density, incipientDensity, new Composition(0.5, 0.5), density > incipientDensity);
}
