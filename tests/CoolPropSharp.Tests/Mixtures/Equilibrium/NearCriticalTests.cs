using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// Checks states with liquid and vapour just below the critical point. There, both phases are similar, and the range of pressures
/// with two phases is narrow. No other program is needed: such a state must fulfil the conditions of equilibrium, and every bubble
/// point and dew point must lie on the phase envelope, which is calculated in another way.
/// </summary>
[TestClass]
public sealed class NearCriticalTests
{
    [TestMethod]
    [DataRow("R455A.mix")]
    [DataRow("R454C.mix")]
    [DataRow("R407F.mix")]
    [DataRow("R448A.mix")]
    [DataRow("R513A.mix")]
    [DataRow("CarbonDioxide[0.9]&n-Propane[0.1]")]
    [DataRow("GERG2008::Methane[0.9]&Ethane[0.07]&n-Butane[0.03]")]
    public void Every_bubble_point_and_dew_point_up_to_the_critical_pressure_is_found(string fluid)
    {
        const int Count = 12;
        const double Nearest = 0.9995;
        var mixture = (MixtureModel)Fluid.Load(fluid);
        CriticalPoint critical = mixture.FindCriticalPoints().First(point => point.IsStable);
        PhaseEnvelope envelope = mixture.CalculatePhaseEnvelope();
        for (int i = 0; i < Count; i++)
        {
            double pressure = critical.Pressure * (0.95 + (Nearest - 0.95) * i / (Count - 1));
            IReadOnlyList<PhaseEnvelopePoint> expected = envelope.FindPoints(Property.Pressure, pressure);
            foreach (double quality in new[] { 0.0, 1.0 })
            {
                MixtureState state = mixture.StateAt(Property.Pressure, pressure, Property.MolarQuality, quality);

                EquilibriumAssert.IsEquilibrium(state, 1e-8);
                Assert.IsTrue(
                    expected.Any(point => Math.Abs(point.Temperature / state.Temperature - 1) < 1e-6
                        && Math.Abs(point.MolarDensity / state.MolarDensity - 1) < 1e-3),
                    $"{state.Temperature} K at {pressure} Pa is not on the phase envelope.");
            }
        }
    }

    [TestMethod]
    [DataRow("R454C.mix", 0.5)]
    [DataRow("R455A.mix", 0.5)]
    [DataRow("R407F.mix", 0.3)]
    public void States_between_both_borders_are_found_from_every_pair_of_properties(string fluid, double quality)
    {
        var mixture = (MixtureModel)Fluid.Load(fluid);
        CriticalPoint critical = mixture.FindCriticalPoints().First(point => point.IsStable);
        MixtureState known = mixture.StateAt(Property.Pressure, 0.999 * critical.Pressure, Property.MolarQuality, quality);
        EquilibriumAssert.IsEquilibrium(known, 1e-8);

        foreach ((Property first, Property second) in new[]
        {
            (Property.Temperature, Property.MolarDensity),
            (Property.Temperature, Property.MolarQuality),
            (Property.MolarDensity, Property.MolarEnthalpy),
            (Property.MolarDensity, Property.MolarInternalEnergy),
            (Property.Pressure, Property.MolarDensity),
        })
        {
            MixtureState state = mixture.StateAt(first, known[first], second, known[second]);

            Assert.AreEqual(known.Temperature, state.Temperature, 1e-6 * known.Temperature, $"{first} and {second}");
            Assert.AreEqual(quality, state.VapourQuality!.Value, 1e-3, $"{first} and {second}");
        }
    }

    /// <summary>The usual search ends at a state of 98 K here, which is not stable. That must not stop the other ways.</summary>
    [TestMethod]
    public void A_meaningless_result_of_the_usual_search_does_not_hide_the_right_one()
    {
        const double Pressure = 4507896.474116809;
        var mixture = (MixtureModel)Fluid.Load("R448A.mix");

        MixtureState state = mixture.StateAt(Property.Pressure, Pressure, Property.MolarQuality, 1);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        Assert.IsTrue(mixture.CalculatePhaseEnvelope().FindPoints(Property.Pressure, Pressure)
            .Any(point => Math.Abs(point.Temperature / state.Temperature - 1) < 1e-6));
    }

    [TestMethod]
    public void Above_the_highest_boiling_pressure_there_is_still_a_clear_refusal()
    {
        var mixture = (MixtureModel)Fluid.Load("R455A.mix");
        double pressure = 1.02 * mixture.CalculatePhaseEnvelope().Cricondenbar.Pressure;

        var error = Assert.ThrowsException<SolutionNotFoundException>(
            () => mixture.StateAt(Property.Pressure, pressure, Property.MolarQuality, 0.5));

        StringAssert.Contains(error.Message, "highest one");
    }
}
