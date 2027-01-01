using CoolPropSharp.PcSaft;
using CoolPropSharp.PcSaft.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PcSaft;

/// <summary>Single substances. Every result is checked for what it must fulfil, without reference values.</summary>
[TestClass]
public class PcSaftPureSubstanceTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property D = Property.MolarDensity;
    private const Property Q = Property.MolarQuality;

    private static readonly PcSaftModel s_propane = PcSaftModel.Create("PROPANE");

    [TestMethod]
    public void Every_neutral_substance_boils_with_equal_pressure_and_fugacity_in_both_phases()
    {
        foreach (PcSaftComponent component in PcSaftComponent.All.Where(component => !component.IsIon))
        {
            PcSaftModel model = PcSaftModel.Create(component.Name);
            double highest = Critical(component)?.Temperature ?? model.Equation.TemperatureRange.Highest;
            foreach (double part in new[] { 0.6, 0.8, 0.95, 0.999 })
            {
                MixtureState state = model.StateAt(T, part * highest, Q, 0.3);

                AssertIsEquilibrium(model, state, $"{component} at {part * highest} K");
            }
        }
    }

    [TestMethod]
    public void The_boiling_temperature_is_the_inverse_of_the_vapour_pressure()
    {
        foreach (string name in new[] { "PROPANE", "TOLUENE", "METHANOL", "ACETONE", "HYDROGEN", "N-EICOSANE" })
        {
            PcSaftModel model = PcSaftModel.Create(name);
            double critical = Critical(PcSaftComponent.Find(name))!.Temperature;
            foreach (double part in new[] { 0.4, 0.7, 0.9, 0.9999 })
            {
                double pressure = model.StateAt(T, part * critical, Q, 0).Pressure;

                AssertAreClose(part * critical, model.StateAt(P, pressure, Q, 1).Temperature, 1e-10, name);
            }
        }
    }

    [TestMethod]
    public void Temperature_with_pressure_and_with_density_give_the_same_state()
    {
        var random = new Random(20261);
        PcSaftComponent[] neutral = [.. PcSaftComponent.All.Where(component => !component.IsIon && !component.IsWater)];
        for (int i = 0; i < 200; i++)
        {
            PcSaftComponent component = neutral[random.Next(neutral.Length)];
            PcSaftModel model = PcSaftModel.Create(component.Name);
            double temperature = (0.45 + 1.5 * random.NextDouble()) * Critical(component)!.Temperature;
            double pressure = Math.Pow(10, 2 + 6 * random.NextDouble());

            MixtureState state = model.StateAt(T, temperature, P, pressure);
            MixtureState again = model.StateAt(T, temperature, D, state.MolarDensity);

            string what = $"{component} at {temperature} K and {pressure} Pa";
            Assert.AreEqual(state.Phase, again.Phase, what);
            Assert.IsNull(state.VapourQuality, what);
            UniformPhase phase = PhaseOf(model, again);
            Assert.AreEqual(0, (again.Pressure - pressure) / (phase.PressureSlope * phase.Density), 1e-12, what);
        }
    }

    [TestMethod]
    public void Between_the_saturated_densities_liquid_and_vapour_coexist()
    {
        MixtureState boiling = s_propane.StateAt(T, 300, Q, 0.25);

        MixtureState state = s_propane.StateAt(T, 300, D, boiling.MolarDensity);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        Assert.AreEqual(0.25, state.VapourQuality!.Value, 1e-12);
        AssertAreClose(boiling.Pressure, state.Pressure, 1e-14);
        double volume = 0.75 / state.Liquid!.MolarDensity + 0.25 / state.Vapour!.MolarDensity;
        AssertAreClose(1 / state.MolarDensity, volume, 1e-14);
    }

    [TestMethod]
    public void At_the_critical_point_slope_and_curvature_of_the_isotherm_vanish()
    {
        foreach (string name in new[] { "METHANE", "PROPANE", "TOLUENE", "METHANOL", "ACETONE" })
        {
            UniformPhase critical = Critical(PcSaftComponent.Find(name))!;
            double scale = 8.314 * critical.Temperature;
            double step = 1e-3 * critical.Density;
            double curvature = critical.WithDensity(critical.Density + step).PressureSlope
                - critical.WithDensity(critical.Density - step).PressureSlope;

            Assert.AreEqual(0, critical.PressureSlope / scale, 1e-9, name);
            Assert.AreEqual(0, curvature / scale, 1e-6, name);
        }
    }

    [TestMethod]
    public void Phases_have_the_names_of_the_original()
    {
        Assert.AreEqual(Phase.Liquid, s_propane.StateAt(T, 300, P, 2e6).Phase);
        Assert.AreEqual(Phase.Gas, s_propane.StateAt(T, 300, P, 1e5).Phase);
        Assert.AreEqual(Phase.Supercritical, s_propane.StateAt(T, 400, P, 1e6).Phase);
        Assert.AreEqual(Phase.Supercritical, s_propane.StateAt(T, 400, P, 6e6).Phase);
        Assert.AreEqual(Phase.Liquid, s_propane.StateAt(T, 300, P, 6e6).Phase);
        Assert.AreEqual(Phase.TwoPhase, s_propane.StateAt(T, 300, Q, 0).Phase);
    }

    [TestMethod]
    public void A_metastable_phase_can_be_imposed()
    {
        double boiling = s_propane.StateAt(T, 300, Q, 0).Pressure;

        MixtureState superheated = s_propane.StateAt(T, 300, P, 0.8 * boiling, Phase.Liquid);
        MixtureState supersaturated = s_propane.StateAt(T, 300, P, 1.1 * boiling, Phase.Gas);

        Assert.IsTrue(superheated.MolarDensity > 10000);
        Assert.IsTrue(supersaturated.MolarDensity < 1000);
        Assert.ThrowsException<SolutionNotFoundException>(() => s_propane.StateAt(T, 250, P, 3e7, Phase.Gas));
    }

    [TestMethod]
    public void Two_phases_are_accepted_where_the_fluid_boils_and_refused_where_it_is_uniform()
    {
        PcSaftModel mixture = PcSaftModel.Create(["METHANE", "N-BUTANE"], new Composition(0.5, 0.5));
        foreach (PcSaftModel model in new[] { s_propane, mixture })
        {
            MixtureState boiling = model.StateAt(T, 280, Q, 0.5);

            MixtureState imposed = model.StateAt(T, 280, D, boiling.MolarDensity, Phase.TwoPhase);

            Assert.AreEqual(0.5, imposed.VapourQuality!.Value, 1e-10);
            var error = Assert.ThrowsException<OutOfRangeException>(
                () => model.StateAt(T, 280, D, 1, Phase.TwoPhase));
            StringAssert.Contains(error.Message, "imposed as two-phase");
        }
    }

    [TestMethod]
    public void Above_the_critical_point_nothing_boils()
    {
        var hot = Assert.ThrowsException<SolutionNotFoundException>(() => s_propane.StateAt(T, 400, Q, 0));
        var dense = Assert.ThrowsException<SolutionNotFoundException>(() => s_propane.StateAt(P, 1e7, Q, 0));

        StringAssert.Contains(hot.Message, "375.14");
        StringAssert.Contains(dense.Message, "4607729");
    }

    [TestMethod]
    public void The_vapour_over_a_very_cold_liquid_has_all_digits()
    {
        // The original does not find this state. At so low a pressure the vapour is an ideal gas.
        MixtureState state = PcSaftModel.Create("N-HEXADECANE").StateAt(T, 150, Q, 0);

        Assert.IsTrue(state.Pressure is > 0 and < 1e-10, $"{state.Pressure}");
        MixtureState vapour = state.Vapour!;
        AssertAreClose(state[Property.GasConstant] * 150 * vapour.MolarDensity, state.Pressure, 1e-13);
        AssertAreClose(state.Liquid!.FugacityOf(0), vapour.FugacityOf(0), 1e-10);
    }

    [TestMethod]
    public void Strong_bonds_in_a_cold_and_thin_vapour_do_no_harm()
    {
        // The search for this vapour pressure passes densities so low that their squares are rounded to zero.
        PcSaftModel acid = PcSaftModel.Create("ACETIC ACID");

        MixtureState state = acid.StateAt(T, 148.0337, Q, 0.3);

        AssertIsEquilibrium(acid, state, "cold acetic acid");
    }

    [TestMethod]
    [DataRow(Property.Temperature, 10.0, Property.Pressure, 1e5, "can be used from 20.81 K on")]
    [DataRow(Property.Temperature, 300.0, Property.MolarDensity, 5e4, "molecules would overlap")]
    public void Input_far_from_every_measurement_is_refused_with_a_reason(
        Property first, double value1, Property second, double value2, string reason)
    {
        var refusal = Assert.ThrowsException<OutOfRangeException>(
            () => s_propane.StateAt(first, value1, second, value2));

        StringAssert.Contains(refusal.Message, reason);
    }

    [TestMethod]
    [DataRow("PROPANE", Property.Pressure, 1e-60, "too low")]
    [DataRow("N-EICOSANE", Property.Temperature, 100.0, "no liquid at all")]
    public void Far_below_the_freezing_point_nothing_boils(string name, Property known, double value, string reason)
    {
        var refusal = Assert.ThrowsException<SolutionNotFoundException>(
            () => PcSaftModel.Create(name).StateAt(known, value, Q, 0));

        StringAssert.Contains(refusal.Message, reason);
    }

    /// <summary>
    /// The equation of these substances has a gas at the lowest temperatures, but no pressure at which there is a liquid. Then
    /// a stable phase cannot be named. Only the gas on its own can be calculated.
    /// </summary>
    [TestMethod]
    [DataRow("1-HEPTENE", 70)]
    [DataRow("N-DECANE", 60)]
    [DataRow("ACETONE", 80)]
    public void Where_the_equation_has_no_liquid_only_an_imposed_gas_is_calculated(string name, double temperature)
    {
        PcSaftModel model = PcSaftModel.Create(name);
        (Property Property, double Value)[] inputs = [(P, 1000), (D, 0.29), (Q, 0.5)];
        foreach ((Property property, double value) in inputs)
        {
            var refusal = Assert.ThrowsException<SolutionNotFoundException>(() => model.StateAt(T, temperature, property, value));
            StringAssert.Contains(refusal.Message, "no liquid at all");
        }

        MixtureState gas = model.StateAt(T, temperature, P, 1, Phase.Gas);

        AssertAreClose(1 / (gas[Property.GasConstant] * temperature), gas.MolarDensity, 0.01);
    }

    [TestMethod]
    public void Impossible_input_is_refused_with_a_reason()
    {
        Assert.ThrowsException<OutOfRangeException>(() => s_propane.StateAt(T, -1, P, 1e5));
        Assert.ThrowsException<OutOfRangeException>(() => s_propane.StateAt(T, 300, P, 0));
        Assert.ThrowsException<OutOfRangeException>(() => s_propane.StateAt(T, 300, Q, 1.1));
        Assert.ThrowsException<OutOfRangeException>(() => s_propane.StateAt(T, 300, P, 1e13));
        Assert.ThrowsException<UnsupportedInputException>(() => s_propane.StateAt(P, 1e5, Property.MolarEnthalpy, 0));
        Assert.ThrowsException<OutOfRangeException>(() => PcSaftModel.Create("WATER").StateAt(T, 250, P, 1e5));
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => s_propane.StateAt(T, 300, P, 1e5)[Property.MolarEnthalpy]);
    }

    private static UniformPhase? Critical(PcSaftComponent component) =>
        PureCriticalPoint.Find(new PcSaftEquation([component], new PcSaftInteraction[1, 1]));

    private static UniformPhase PhaseOf(PcSaftModel model, MixtureState state) =>
        new(model.Equation, state.Temperature, state.MolarDensity, [1]);

    private static void AssertIsEquilibrium(PcSaftModel model, MixtureState state, string what)
    {
        UniformPhase liquid = PhaseOf(model, state.Liquid!);
        UniformPhase vapour = PhaseOf(model, state.Vapour!);

        Assert.IsTrue(liquid.Density > vapour.Density, what);
        Assert.AreEqual(0, (liquid.Pressure - state.Pressure) / (liquid.PressureSlope * liquid.Density), 1e-12, what);
        Assert.AreEqual(1, vapour.Pressure / state.Pressure, 1e-9, what);
        Assert.AreEqual(liquid.EscapingTendencyOf(0), vapour.EscapingTendencyOf(0), 1e-10, what);
    }
}
