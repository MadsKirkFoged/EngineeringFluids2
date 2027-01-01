using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Cubics;

/// <summary>States of pure fluids, checked against themselves: any two properties must lead back to the same state.</summary>
[TestClass]
public sealed class PureCubicStateTests
{
    private static readonly Property[] s_inputs =
    [
        Property.Temperature, Property.Pressure, Property.MolarDensity, Property.MolarEnthalpy, Property.MolarEntropy,
        Property.MolarInternalEnergy,
    ];

    private static readonly CubicModel[] s_models =
    [
        CubicModel.Create(CubicEquation.SoaveRedlichKwong, CubicFluid.Find("Propane")),
        CubicModel.Create(CubicEquation.PengRobinson, CubicFluid.Find("Water")),
        CubicModel.Create(CubicEquation.PengRobinson, CubicFluid.Find("Helium")),
        CubicModel.Create(CubicEquation.SoaveRedlichKwong, CubicFluid.Find("R134a") with { VolumeTranslation = 5e-6 }),
        CubicModel.Create(
            CubicEquation.PengRobinson,
            CubicFluid.Find("Propane") with { Attraction = new TwuAttraction(0.4, 0.87, 1.9) }),
    ];

    public static IEnumerable<object[]> Models =>
        s_models.Select((model, index) => new object[] { index, model.Name });

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void Every_pair_of_properties_leads_back_to_a_uniform_state(int index, string name)
    {
        (double ReducedTemperature, double ReducedPressure)[] conditions =
            [(0.6, 1.05), (0.6, 0.001), (0.9, 0.2), (0.95, 30), (1.02, 1.1), (1.3, 0.01), (2, 20)];
        CubicModel model = s_models[index];
        foreach ((double temperature, double pressure) in conditions)
        {
            AssertRoundTrips(name, model.StateAt(
                Property.Temperature, temperature * model.Constant(Property.CriticalTemperature),
                Property.Pressure, pressure * model.Constant(Property.CriticalPressure)));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void Every_pair_of_properties_leads_back_to_a_boiling_state(int index, string name)
    {
        CubicModel model = s_models[index];
        foreach (double temperature in new[] { 0.5, 0.8, 0.99 })
        {
            foreach (double quality in new[] { 0.01, 0.4, 0.98 })
            {
                CubicState state = model.StateAt(
                    Property.Temperature, temperature * model.Constant(Property.CriticalTemperature),
                    Property.MolarQuality, quality);
                AssertRoundTrips(name, state);
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void Liquid_and_vapour_are_in_equilibrium_from_the_coldest_state_to_the_critical_point(int index, string name)
    {
        CubicModel model = s_models[index];
        double critical = model.Constant(Property.CriticalTemperature);
        for (double temperature = 0.4 * critical; temperature < critical; temperature += 0.0499 * critical)
        {
            CubicState state = model.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0.5);
            CubicState liquid = state.Liquid!;
            CubicState vapour = state.Vapour!;

            // The tables of Bell and Deiters are exact to about 12 digits. In a cold liquid, much of this is lost.
            Close.AssertAreClose(vapour.FugacityOf(0), liquid.FugacityOf(0), 1e-10, name);
            Close.AssertAreClose(
                state.Pressure, model.AtComposition.Equation.PressureAt(temperature, vapour.MolarDensity).Pressure, 1e-10, name);
            double fromLiquid = model.AtComposition.Equation.PressureAt(temperature, liquid.MolarDensity).Pressure;
            double thermal = liquid.MolarDensity * model.Constant(Property.GasConstant) * temperature;
            Assert.AreEqual(state.Pressure, fromLiquid, 1e-10 * thermal, name);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void The_slope_of_the_vapour_pressure_fulfils_the_equation_of_Clausius_and_Clapeyron(int index, string name)
    {
        CubicModel model = s_models[index];
        double temperature = 0.7 * model.Constant(Property.CriticalTemperature);
        double PressureAt(double t) => model.StateAt(Property.Temperature, t, Property.MolarQuality, 0).Pressure;
        double step = 1e-4 * temperature;

        CubicState state = model.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0.3);
        double slope = state.SaturationDerivative(Property.Pressure, Property.Temperature);
        double heat = state.Vapour![Property.MolarEnthalpy] - state.Liquid![Property.MolarEnthalpy];
        double expansion = 1 / state.Vapour.MolarDensity - 1 / state.Liquid.MolarDensity;

        Close.AssertAreClose((PressureAt(temperature + step) - PressureAt(temperature - step)) / (2 * step), slope, 1e-6, name);
        Close.AssertAreClose(heat / (temperature * expansion), slope, 1e-9, name);
    }

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void The_boiling_temperature_is_the_inverse_of_the_vapour_pressure(int index, string name)
    {
        CubicModel model = s_models[index];
        double critical = model.Constant(Property.CriticalTemperature);
        foreach (double part in new[] { 0.34, 0.5, 0.7, 0.9, 0.99, 0.9999, 1 - 1e-7, 1 - 1e-9 })
        {
            double pressure = model.StateAt(Property.Temperature, part * critical, Property.MolarQuality, 0).Pressure;

            CubicState state = model.StateAt(Property.Pressure, pressure, Property.MolarQuality, 0);

            Close.AssertAreClose(part * critical, state.Temperature, 1e-10, $"{name} at {part}");
        }
    }

    [TestMethod]
    public void Volume_translation_shifts_every_volume_and_leaves_the_vapour_pressure()
    {
        const double Shift = 4e-6;
        CubicFluid fluid = CubicFluid.Find("R134a");
        CubicModel plain = CubicModel.Create(CubicEquation.PengRobinson, fluid);
        CubicModel shifted = plain.WithFluid(0, fluid with { VolumeTranslation = Shift });

        CubicState a = plain.StateAt(Property.Temperature, 280, Property.MolarQuality, 0);
        CubicState b = shifted.StateAt(Property.Temperature, 280, Property.MolarQuality, 0);

        Close.AssertAreClose(a.Pressure, b.Pressure, 1e-14);
        Assert.AreEqual(Shift, 1 / a.MolarDensity - 1 / b.MolarDensity, 1e-15);
        Assert.AreEqual(Shift, 1 / a.Vapour!.MolarDensity - 1 / b.Vapour!.MolarDensity, 1e-14);
    }

    [TestMethod]
    public void The_pressure_has_a_horizontal_inflection_at_the_critical_point()
    {
        foreach (CubicModel model in s_models)
        {
            double temperature = model.Constant(Property.CriticalTemperature);
            double density = model.Constant(Property.CriticalMolarDensity);
            CubicState state = model.StateAt(Property.Temperature, temperature, Property.MolarDensity, density);

            double scale = model.Constant(Property.GasConstant) * temperature;
            Assert.AreEqual(model.Constant(Property.CriticalPressure), state.Pressure, 1e-12 * density * scale);
            double slope = state.PartialDerivative(Property.Pressure, Property.MolarDensity, Property.Temperature);
            Assert.AreEqual(0, slope, 1e-12 * scale);
        }
    }

    [TestMethod]
    [DataRow(200, 1e6, Phase.Liquid)]
    [DataRow(350, 1e5, Phase.Gas)]
    [DataRow(350, 6e6, Phase.SupercriticalLiquid)]
    [DataRow(400, 1e5, Phase.SupercriticalGas)]
    [DataRow(400, 6e6, Phase.Supercritical)]
    public void Phases_of_propane_do_not_depend_on_the_inputs(double temperature, double pressure, Phase expected)
    {
        CubicModel propane = s_models[0];

        CubicState state = propane.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        Assert.AreEqual(expected, state.Phase);
        Assert.AreEqual(
            expected,
            propane.StateAt(Property.Temperature, temperature, Property.MolarDensity, state.MolarDensity).Phase);
        Assert.AreEqual(
            expected,
            propane.StateAt(Property.Pressure, pressure, Property.MolarEnthalpy, state[Property.MolarEnthalpy]).Phase);
    }

    [TestMethod]
    public void An_imposed_phase_gives_the_metastable_liquid_or_gas()
    {
        CubicModel propane = s_models[0];
        CubicState boiling = propane.StateAt(Property.Temperature, 300, Property.MolarQuality, 0);
        double below = 0.9 * boiling.Pressure;

        CubicState liquid = propane.StateAt(Property.Temperature, 300, Property.Pressure, below, Phase.Liquid);
        CubicState gas = propane.StateAt(Property.Temperature, 300, Property.Pressure, below, Phase.Gas);
        CubicState stable = propane.StateAt(Property.Temperature, 300, Property.Pressure, below);

        Assert.AreEqual(gas.MolarDensity, stable.MolarDensity);
        Assert.IsTrue(liquid.MolarDensity > 0.9 * boiling.MolarDensity);
        Assert.IsTrue(liquid.FugacityOf(0) > gas.FugacityOf(0), "The metastable phase has the higher fugacity.");
    }

    [TestMethod]
    [DataRow(Property.MolarEntropy)]
    [DataRow(Property.MolarInternalEnergy)]
    [DataRow(Property.MolarDensity)]
    public void An_imposed_phase_that_is_metastable_is_kept_with_all_inputs(Property property)
    {
        CubicModel propane = s_models[0];
        double pressure = propane.StateAt(Property.Temperature, 300, Property.MolarQuality, 0).Pressure;
        foreach ((Phase phase, double metastable) in new[] { (Phase.Liquid, 0.9), (Phase.Gas, 1.1) })
        {
            CubicState state = propane.StateAt(
                Property.Temperature, 300, Property.Pressure, metastable * pressure, phase);

            CubicState back = propane.StateAt(Property.Temperature, 300, property, state[property], phase);

            Close.AssertAreClose(state.MolarDensity, back.MolarDensity, 1e-10);
            Assert.AreEqual(phase, back.Phase);
        }
    }

    [TestMethod]
    public void A_phase_that_does_not_exist_cannot_be_imposed()
    {
        CubicModel propane = s_models[0];
        CubicState liquid = propane.StateAt(Property.Temperature, 300, Property.Pressure, 5e6);
        CubicState boiling = propane.StateAt(Property.Temperature, 300, Property.MolarQuality, 0.5);

        // This entropy belongs to a liquid, and that one to a fluid that is unstable if it stays uniform.
        Assert.ThrowsException<OutOfRangeException>(() => propane.StateAt(
            Property.Temperature, 300, Property.MolarEntropy, liquid[Property.MolarEntropy], Phase.Gas));
        Assert.ThrowsException<OutOfRangeException>(() => propane.StateAt(
            Property.Temperature, 300, Property.MolarEntropy, boiling[Property.MolarEntropy], Phase.Liquid));
        Assert.ThrowsException<UnsupportedInputException>(() => propane.StateAt(
            Property.Temperature, 300, Property.MolarEntropy, liquid[Property.MolarEntropy], Phase.Supercritical));
        Assert.ThrowsException<UnsupportedInputException>(() => propane.StateAt(
            Property.Temperature, 300, Property.Pressure, 9e5, Phase.Supercritical));
        Assert.ThrowsException<UnsupportedInputException>(() => propane.StateAt(
            Property.Temperature, 300, Property.Pressure, 9e5, Phase.TwoPhase));
    }

    [TestMethod]
    public void A_saturated_state_is_found_from_its_quality_and_its_internal_energy()
    {
        CubicModel propane = s_models[0];
        CubicState liquid = propane.StateAt(Property.Temperature, 300, Property.MolarQuality, 0);

        CubicState again = propane.StateAt(
            Property.MolarInternalEnergy, liquid[Property.MolarInternalEnergy], Property.MolarQuality, 0);

        Close.AssertAreClose(300, again.Temperature, 1e-9);
    }

    [TestMethod]
    public void The_original_has_no_transport_properties_and_neither_has_this_library()
    {
        CubicState state = s_models[0].StateAt(Property.Temperature, 300, Property.Pressure, 1e5);

        foreach (Property property in new[]
                 {
                     Property.Viscosity, Property.ThermalConductivity, Property.PrandtlNumber, Property.SurfaceTension,
                 })
        {
            Assert.ThrowsException<PropertyNotAvailableException>(() => state[property]);
        }
    }

    [TestMethod]
    public void States_that_cannot_exist_are_refused_with_a_reason()
    {
        CubicModel propane = s_models[0];
        double packed = propane.AtComposition.DensityOfClosePacking;

        Assert.ThrowsException<OutOfRangeException>(
            () => propane.StateAt(Property.Temperature, 300, Property.MolarDensity, packed));
        Assert.ThrowsException<OutOfRangeException>(
            () => propane.StateAt(Property.Temperature, 400, Property.MolarQuality, 0.5));
        Assert.ThrowsException<UnsupportedInputException>(
            () => propane.StateAt(Property.Temperature, 300, Property.MolarEnthalpy, 1e4));
        Assert.ThrowsException<PropertyNotAvailableException>(propane.CalculatePhaseEnvelope);
    }

    private static void AssertRoundTrips(string name, CubicState state)
    {
        for (int i = 0; i < s_inputs.Length; i++)
        {
            for (int j = i + 1; j < s_inputs.Length; j++)
            {
                (Property a, Property b) = (s_inputs[i], s_inputs[j]);
                bool isImpossible = (a, b) is (Property.Temperature, Property.MolarEnthalpy)
                    or (Property.MolarEnthalpy, Property.MolarInternalEnergy)
                    or (Property.MolarEntropy, Property.MolarInternalEnergy)
                    || (state.VapourQuality is not null && a == Property.Temperature && b == Property.Pressure);
                if (isImpossible)
                {
                    continue;
                }

                CubicState found = state.Model.StateAt(b, state[b], a, state[a]);

                // In a cold liquid, the last digits of the density decide about the pressure. So density is compared.
                string pair = $"{name} at {state.Temperature} K and {state.Pressure} Pa from {a} and {b}";
                Close.AssertAreClose(state.Temperature, found.Temperature, 1e-9, pair);
                Close.AssertAreClose(state.MolarDensity, found.MolarDensity, 1e-8, pair);
                Assert.AreEqual(state.Phase, found.Phase, pair);
                if (state.VapourQuality is { } quality)
                {
                    Assert.AreEqual(quality, found.VapourQuality!.Value, 1e-9, pair);
                }
            }
        }
    }


    /// <summary>So close to the critical pressure the fluid boils at the critical temperature, where its heat capacity is infinite.</summary>
    [TestMethod]
    [DataRow("R23")]
    [DataRow("R123")]
    public void Every_energy_leads_to_a_state_just_below_the_critical_pressure(string name)
    {
        CubicModel model = CubicModel.Create(CubicEquation.SoaveRedlichKwong, CubicFluid.Find(name));
        double pressure = model.Constant(Property.CriticalPressure) * (1 - 1e-12);
        foreach (double reducedTemperature in new[] { 0.75, 1.4 })
        {
            double temperature = reducedTemperature * model.Constant(Property.CriticalTemperature);
            CubicState known = model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
            foreach (Property energy in new[] { Property.MolarEnthalpy, Property.MolarEntropy, Property.MolarInternalEnergy })
            {
                CubicState found = model.StateAt(Property.Pressure, pressure, energy, known[energy]);
                Assert.AreEqual(temperature, found.Temperature, 1e-8, $"{energy}");
            }
        }
    }

    /// <summary>
    /// The entropy is not steady at the lowest temperature of the saturation curve. A search that begins there, because the one
    /// before ended there, once missed these states.
    /// </summary>
    [TestMethod]
    public void Enthalpy_and_entropy_lead_to_a_state_although_a_search_ended_at_the_limit()
    {
        CubicModel benzene = CubicModel.Create(CubicEquation.PengRobinson, CubicFluid.Find("Benzene") with
        {
            Attraction = new TwuAttraction(0.520, 0.765, 2.294),
            VolumeTranslation = 9.59e-6,
        });
        CubicModel nitrogen = CubicModel.Create(CubicEquation.SoaveRedlichKwong, CubicFluid.Find("Nitrogen") with
        {
            Attraction = new MathiasCopemanAttraction(0.306, -0.458, -0.128),
            VolumeTranslation = -9.535e-6,
        });

        AssertFinds(benzene, 14434.947352056979, 41.792040399242765, 447.35975141418186);
        AssertFinds(nitrogen, -1918.3028251767971, 85.79110279057114, 47.39669325366344);

        static void AssertFinds(CubicModel model, double enthalpy, double entropy, double temperature) => Assert.AreEqual(
            temperature,
            model.StateAt(Property.MolarEnthalpy, enthalpy, Property.MolarEntropy, entropy).Temperature,
            1e-7);
    }
}
