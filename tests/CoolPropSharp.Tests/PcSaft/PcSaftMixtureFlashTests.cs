using CoolPropSharp.PcSaft.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PcSaft;

/// <summary>
/// Mixtures of neutral substances and salt solutions. Every result is checked for what it must fulfil: equal pressures
/// and fugacities, and a closed material balance.
/// </summary>
[TestClass]
public class PcSaftMixtureFlashTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property D = Property.MolarDensity;
    private const Property Q = Property.MolarQuality;

    private static readonly PcSaftModel s_methaneAndButane = Mixture("METHANE&N-BUTANE", 0.5, 0.5);

    /// <summary>Mixtures without a second liquid in the range of the tests.</summary>
    private static IEnumerable<object[]> Mixtures =>
    [
        ["METHANE&N-BUTANE", 0.5, 0.5, 0, 180, 300],
        ["PROPANE&N-BUTANE", 0.2, 0.8, 0, 200, 360],
        ["CARBON DIOXIDE&PROPANE", 0.6, 0.4, 0, 220, 300],
        ["METHANOL&CYCLOHEXANE", 0.3, 0.7, 0, 335, 450],
        ["METHANE&N-BUTANE&CARBON DIOXIDE", 0.4, 0.35, 0.25, 200, 290],
        ["Na+&Cl-&WATER", 0.05, 0.05, 0.9, 280, 440],
        ["Ca2+&Cl-&WATER", 0.01, 0.02, 0.97, 280, 440],
    ];

    [TestMethod]
    [DynamicData(nameof(Mixtures))]
    public void Liquid_and_vapour_are_in_equilibrium(
        string names, double a, double b, double c, double coldest, double hottest)
    {
        PcSaftModel mixture = Mixture(names, a, b, c);
        double highestQuality = IonsIn(mixture) == 0 ? 1 : 0.95 * (1 - IonsIn(mixture));
        foreach (double part in new[] { 0.0, 0.4, 0.8, 1 })
        {
            double temperature = coldest + part * (hottest - coldest);
            foreach (double quality in new[] { 0, 0.01, 0.5, 0.9 }.Append(highestQuality).Where(q => q <= highestQuality))
            {
                MixtureState state = mixture.StateAt(T, temperature, Q, quality);

                AssertIsEquilibrium(mixture, state, $"{names} at {temperature} K with quality {quality}");
                AssertAreClose(temperature, state.Temperature, 1e-14);
                AssertAreClose(quality, state.VapourQuality!.Value, 1e-14);
            }
        }
    }

    /// <summary>Methane is no vapour at this pressure, but a second liquid. The original has the same pressure.</summary>
    [TestMethod]
    public void A_vapour_quality_can_belong_to_two_liquids()
    {
        PcSaftModel mixture = Mixture("METHANE&N-HEPTANE", 0.639421, 0.360579);

        MixtureState state = mixture.StateAt(T, 186.2045, Q, 0);

        AssertIsEquilibrium(mixture, state, "methane and heptane");
        AssertAreClose(5740394.475, state.Pressure, 1e-7); // From the CoolProp 8.1.0 DLL.
    }

    [TestMethod]
    public void A_mixture_is_refused_with_the_name_of_the_component_whose_liquid_does_not_exist()
    {
        PcSaftModel mixture = Mixture("1-HEPTENE&HYDROGEN", 0.151889, 0.848111);

        var refusal = Assert.ThrowsException<SolutionNotFoundException>(() => mixture.StateAt(T, 70, P, 1627.131));

        StringAssert.Contains(refusal.Message, "1-HEPTENE");
        Assert.AreEqual(0.848111, mixture.StateAt(T, 70, P, 1627.131, Phase.Gas).Model.Composition[1]);
    }

    [TestMethod]
    [DynamicData(nameof(Mixtures))]
    public void All_pairs_of_properties_lead_to_the_same_state(
        string names, double a, double b, double c, double coldest, double hottest)
    {
        PcSaftModel mixture = Mixture(names, a, b, c);
        foreach (double quality in new[] { 0.02, 0.4, 0.8 })
        {
            MixtureState state = mixture.StateAt(T, 0.5 * (coldest + hottest), Q, quality);

            MixtureState[] others =
            [
                mixture.StateAt(P, state.Pressure, Q, quality),
                mixture.StateAt(T, state.Temperature, P, state.Pressure),
                mixture.StateAt(T, state.Temperature, D, state.MolarDensity),
                mixture.StateAt(T, state.Temperature, Property.MassDensity, state[Property.MassDensity]),
                mixture.StateAt(T, state.Temperature, Property.MassQuality, state[Property.MassQuality]),
                mixture.StateAt(P, state.Pressure, Property.MassQuality, state[Property.MassQuality]),
            ];

            foreach (MixtureState other in others)
            {
                AssertAreClose(state.Temperature, other.Temperature, 1e-10, names);
                AssertAreClose(state.Pressure, other.Pressure, 1e-9, names);
                AssertAreClose(quality, other.VapourQuality!.Value, 1e-7, names);
                AssertAreClose(state.MolarDensity, other.MolarDensity, 1e-7, names);
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Mixtures))]
    public void Next_to_the_two_phase_region_the_mixture_is_uniform(
        string names, double a, double b, double c, double coldest, double hottest)
    {
        PcSaftModel mixture = Mixture(names, a, b, c);
        double temperature = 0.5 * (coldest + hottest);
        double bubble = mixture.StateAt(T, temperature, Q, 0).Pressure;

        Assert.AreEqual(Phase.Liquid, mixture.StateAt(T, temperature, P, 1.001 * bubble).Phase);
        Assert.AreEqual(Phase.TwoPhase, mixture.StateAt(T, temperature, P, 0.999 * bubble).Phase);
        if (IonsIn(mixture) == 0)
        {
            double dew = mixture.StateAt(T, temperature, Q, 1).Pressure;
            Assert.AreEqual(Phase.TwoPhase, mixture.StateAt(T, temperature, P, 1.001 * dew).Phase);
            Assert.AreEqual(Phase.Gas, mixture.StateAt(T, temperature, P, 0.999 * dew).Phase);
        }
    }

    [TestMethod]
    public void Random_states_have_the_properties_that_were_asked_for()
    {
        var random = new Random(20262);
        for (int i = 0; i < 60; i++)
        {
            double methane = 0.02 + 0.96 * random.NextDouble();
            PcSaftModel mixture = Mixture("METHANE&N-BUTANE", methane, 1 - methane);
            double temperature = 180 + 300 * random.NextDouble();
            double pressure = Math.Pow(10, 4 + 3.3 * random.NextDouble());
            string what = $"{mixture.Name} at {temperature} K and {pressure} Pa";

            MixtureState state = mixture.StateAt(T, temperature, P, pressure);

            AssertAreClose(pressure, state.Pressure, 1e-14, what);
            if (state.Phase == Phase.TwoPhase)
            {
                AssertIsEquilibrium(mixture, state, what);
            }
            else
            {
                AssertIsUniformAndStable(mixture, state, what);
            }

            MixtureState again = mixture.StateAt(T, temperature, D, state.MolarDensity);
            Assert.AreEqual(state.Phase, again.Phase, what);
            AssertAreClose(state.MolarDensity, again.MolarDensity, 1e-9, what);
        }
    }

    [TestMethod]
    public void Close_to_the_critical_point_two_dew_pressures_can_exist_and_one_of_them_is_found()
    {
        // Above the critical temperature and below the highest temperature with two phases, a gas first condenses with
        // rising pressure, and then evaporates again.
        PcSaftModel mixture = Mixture("METHANE&N-BUTANE", 0.7, 0.3);
        MixtureState dew = mixture.StateAt(T, 340, Q, 1);

        AssertIsEquilibrium(mixture, dew, "dew point");
        Assert.AreEqual(Phase.Gas, mixture.StateAt(T, 340, P, 0.99 * dew.Pressure).Phase);
        Assert.AreEqual(Phase.TwoPhase, mixture.StateAt(T, 340, P, 1.05 * dew.Pressure).Phase);
        Assert.IsNull(mixture.StateAt(T, 340, P, 2.5e7).VapourQuality);
    }

    [TestMethod]
    public void A_mixture_that_does_not_boil_at_a_temperature_is_refused()
    {
        var error = Assert.ThrowsException<SolutionNotFoundException>(() => s_methaneAndButane.StateAt(T, 450, Q, 0.5));

        StringAssert.Contains(error.Message, "no liquid and vapour with the vapour quality 0.5 at 450 K");
    }

    [TestMethod]
    public void Two_liquids_are_returned_like_liquid_and_vapour()
    {
        PcSaftModel mixture = Mixture("METHANOL&CYCLOHEXANE", 0.5, 0.5);

        MixtureState state = mixture.StateAt(T, 280, P, 1e5);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        Assert.IsTrue(state.Liquid!.MolarDensity > 9000 && state.Vapour!.MolarDensity > 9000);
        for (int i = 0; i < 2; i++)
        {
            AssertAreClose(state.Liquid.FugacityOf(i), state.Vapour!.FugacityOf(i), 1e-9);
        }
    }

    [TestMethod]
    public void Next_to_a_pressure_with_three_phases_the_right_two_are_found()
    {
        // At about 19 kPa the vapour condenses to a second liquid. Below there is one liquid with vapour, above two liquids.
        PcSaftModel mixture = PcSaftModel.Create(["PROPANE", "CARBON DIOXIDE"], new Composition(0.1329, 0.8671));

        for (double pressure = 15000; pressure < 25000; pressure += 250)
        {
            MixtureState state = mixture.StateAt(T, 158.2217, P, pressure);

            AssertIsEquilibrium(mixture, state, $"{pressure} Pa");
        }

        var refusal = Assert.ThrowsException<SolutionNotFoundException>(() => mixture.StateAt(T, 158.2217, D, 3000));
        StringAssert.Contains(refusal.Message, "more than two phases");
    }

    [TestMethod]
    public void Three_phases_are_refused_and_never_returned_as_two()
    {
        PcSaftModel mixture = Mixture("METHANOL&CYCLOHEXANE", 0.5, 0.5);

        var boiling = Assert.ThrowsException<SolutionNotFoundException>(() => mixture.StateAt(T, 280, Q, 0));
        MixtureState uniform = mixture.StateAt(T, 280, P, 1e5, Phase.Liquid);

        StringAssert.Contains(boiling.Message, "separates into more than two phases");
        Assert.AreEqual(Phase.Liquid, uniform.Phase);
    }

    [TestMethod]
    public void The_reason_for_a_refusal_is_not_hidden_by_a_search_in_extreme_cold()
    {
        // The search for two liquids goes on to temperatures at which the hydrogen bonds cannot be calculated.
        PcSaftModel mixture = Mixture("CYCLOHEXANE&METHANOL", 0.2911, 0.7089);

        var refusal = Assert.ThrowsException<SolutionNotFoundException>(() => mixture.StateAt(P, 24.90168, Q, 0));

        StringAssert.Contains(refusal.Message, "separates into more than two phases");
    }

    [TestMethod]
    [DataRow("CYCLOHEXANE&METHANE", 0.182, 293.625, 3.74e7)]
    [DataRow("METHANE&N-HEXANE", 0.8898, 229.935, 1.67e7)]
    public void Phases_close_to_the_critical_point_are_found(string names, double first, double temperature, double pressure)
    {
        MixtureState state = Mixture(names, first, 1 - first).StateAt(T, temperature, P, pressure);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        Assert.AreEqual(1, state.Liquid!.MolarDensity / state.Vapour!.MolarDensity, 0.02);
        AssertAreClose(state.Liquid.FugacityOf(0), state.Vapour.FugacityOf(0), 1e-9);
    }

    [TestMethod]
    public void An_absent_component_changes_nothing()
    {
        PcSaftModel pure = PcSaftModel.Create("N-BUTANE");
        PcSaftModel mixture = Mixture("METHANE&N-BUTANE", 0, 1);

        MixtureState expected = pure.StateAt(T, 300, Q, 0.5);
        MixtureState actual = mixture.StateAt(T, 300, Q, 0.5);

        Assert.AreEqual(expected.Pressure, actual.Pressure);
        Assert.AreEqual(expected.MolarDensity, actual.MolarDensity);
        AssertAreClose(
            expected[Property.ResidualMolarEnthalpy], actual[Property.ResidualMolarEnthalpy], 1e-13);
        Assert.AreEqual(0, actual.FugacityOf(0));
        Assert.IsTrue(actual.Liquid!.FugacityCoefficientOf(0) > 1);
    }

    [TestMethod]
    public void The_order_of_the_components_does_not_matter()
    {
        MixtureState one = Mixture("METHANE&N-BUTANE", 0.3, 0.7).StateAt(T, 260, Q, 0.4);
        MixtureState other = Mixture("N-BUTANE&METHANE", 0.7, 0.3).StateAt(T, 260, Q, 0.4);

        AssertAreClose(one.Pressure, other.Pressure, 1e-11);
        AssertAreClose(one.Liquid!.FugacityOf(0), other.Liquid!.FugacityOf(1), 1e-11);
    }

    [TestMethod]
    public void The_properties_of_two_phases_add_up()
    {
        MixtureState state = s_methaneAndButane.StateAt(T, 240, P, 5e5);
        MixtureState liquid = state.Liquid!;
        MixtureState vapour = state.Vapour!;
        double quality = state.VapourQuality!.Value;
        double energy = state[Property.GasConstant] * state.Temperature;

        // The internal energy of the ideal gas is the same for the mixture and for the phases, so u_res adds up.
        double EnergyOf(MixtureState part) =>
            part[Property.ResidualMolarEnthalpy] - energy * (part[Property.CompressibilityFactor] - 1);
        AssertAreClose((1 - quality) * EnergyOf(liquid) + quality * EnergyOf(vapour), EnergyOf(state), 1e-12);

        // With total volume V and amounts n_i, the pressure is the slope of the Helmholtz energy: p = -dA/dV.
        double HelmholtzAt(double density)
        {
            MixtureState at = s_methaneAndButane.StateAt(T, 240, D, density);
            return energy * (at[Property.ResidualHelmholtz] + Math.Log(density));
        }

        double volume = 1 / state.MolarDensity;
        double step = 1e-3 * volume;
        double pressure = -(HelmholtzAt(1 / (volume + step)) - HelmholtzAt(1 / (volume - step))) / (2 * step);
        AssertAreClose(state.Pressure, pressure, 1e-5);
    }

    [TestMethod]
    public void Ions_stay_in_the_liquid()
    {
        PcSaftModel mixture = Mixture("Na+&Cl-&WATER", 0.05, 0.05, 0.9);

        MixtureState state = mixture.StateAt(T, 350, Q, 0.5);

        Assert.AreEqual(0, state.Vapour!.Model.Composition[0]);
        Assert.AreEqual(1, state.Vapour.Model.Composition[2]);
        AssertAreClose(0.1, state.Liquid!.Model.Composition[0], 1e-12);
        var error = Assert.ThrowsException<OutOfRangeException>(() => mixture.StateAt(T, 350, Q, 0.95));
        StringAssert.Contains(error.Message, "ions do not evaporate");
    }

    [TestMethod]
    public void Salt_lowers_the_vapour_pressure_of_water_more_the_more_there_is()
    {
        double last = PcSaftModel.Create("WATER").StateAt(T, 350, Q, 0).Pressure;
        foreach (double salt in new[] { 1e-6, 0.001, 0.01, 0.03, 0.06 })
        {
            double pressure = Mixture("Na+&Cl-&WATER", salt, salt, 1 - 2 * salt).StateAt(T, 350, Q, 0).Pressure;

            Assert.IsTrue(pressure < last, $"{salt}: {pressure}");
            last = pressure;
        }
    }

    [TestMethod]
    [DataRow(Property.MolarQuality, 0.98)]
    [DataRow(Property.MassQuality, 0.97)]
    public void More_vapour_than_water_is_refused(Property quality, double value)
    {
        // 0.0161 of the ions each leaves 0.9678 of the water, or 0.9293 kg/kg.
        PcSaftModel acetate = PcSaftModel.Create(["Na+", "C2H3O2-", "WATER"], new Composition(0.0161, 0.0161, 0.9678));

        var refusal = Assert.ThrowsException<OutOfRangeException>(
            () => acetate.StateAt(Property.Temperature, 291.1822, quality, value));

        StringAssert.Contains(refusal.Message, "ions do not evaporate");
    }

    [TestMethod]
    public void A_dry_salt_cannot_be_calculated()
    {
        PcSaftModel mixture = Mixture("Na+&Cl-&WATER", 0.05, 0.05, 0.9);

        Assert.ThrowsException<SolutionNotFoundException>(() => mixture.StateAt(T, 350, P, 10));
        Assert.ThrowsException<SolutionNotFoundException>(() => mixture.StateAt(T, 350, D, 0.01));
    }

    private static PcSaftModel Mixture(string names, params double[] fractions)
    {
        string[] components = names.Split('&');
        return PcSaftModel.Create(components, new Composition(fractions.AsSpan(0, components.Length)));
    }

    private static double IonsIn(PcSaftModel mixture) =>
        mixture.Composition.Average(i => mixture.Parameters[i].IsIon ? 1 : 0);

    private static UniformPhase PhaseOf(PcSaftModel mixture, MixtureState state) =>
        new(mixture.Equation, state.Temperature, state.MolarDensity, [.. state.Model.Composition]);

    private static void AssertIsEquilibrium(PcSaftModel mixture, MixtureState state, string what)
    {
        UniformPhase liquid = PhaseOf(mixture, state.Liquid!);
        UniformPhase vapour = PhaseOf(mixture, state.Vapour!);
        double quality = state.VapourQuality!.Value;

        Assert.IsTrue(liquid.PackingFraction > vapour.PackingFraction, what);
        Assert.AreEqual(0, (liquid.Pressure - state.Pressure) / (liquid.PressureSlope * liquid.Density), 1e-10, what);
        Assert.AreEqual(1, vapour.Pressure / state.Pressure, 1e-10, what);
        for (int i = 0; i < mixture.Composition.Count; i++)
        {
            double x = liquid.Fractions[i];
            double y = vapour.Fractions[i];
            Assert.AreEqual(mixture.Composition[i], (1 - quality) * x + quality * y, 1e-10, what);
            if (!mixture.Parameters[i].IsIon)
            {
                double inLiquid = Math.Log(x) + liquid.EscapingTendencyOf(i);
                Assert.AreEqual(inLiquid, Math.Log(y) + vapour.EscapingTendencyOf(i), 1e-8, what);
            }
        }
    }

    /// <summary>
    /// Tries many compositions of a second phase. If the mixture is stable, none of them lowers the Gibbs energy.
    /// </summary>
    private static void AssertIsUniformAndStable(PcSaftModel mixture, MixtureState state, string what)
    {
        UniformPhase phase = PhaseOf(mixture, state);
        double PotentialOf(UniformPhase of, int i) => Math.Log(of.Fractions[i]) + of.EscapingTendencyOf(i);
        for (double x = 0.01; x < 1; x += 0.02)
        {
            UniformPhase trial = new Isotherm(mixture.Equation, state.Temperature, [x, 1 - x]).FindStable(state.Pressure)!;
            double distance = x * (PotentialOf(trial, 0) - PotentialOf(phase, 0))
                + (1 - x) * (PotentialOf(trial, 1) - PotentialOf(phase, 1));

            Assert.IsTrue(distance > -1e-9, $"{what}: {x} gives {distance}");
        }
    }
}
