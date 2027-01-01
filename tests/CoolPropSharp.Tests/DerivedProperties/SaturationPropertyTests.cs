using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.DerivedProperties;

/// <summary>Properties that belong to the boundary between liquid and vapour.</summary>
[TestClass]
public sealed class SaturationPropertyTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property Q = Property.MolarQuality;
    private const Property H = Property.MolarEnthalpy;
    private const Property S = Property.MolarEntropy;

    private const string Blends = "Air;R404A;R407C;R410A;R507A;SES36";
    private const string PureFluids = "Water;CarbonDioxide;Helium;Ammonia;R134a;n-Dodecane;PR::Propane;SRK::Nitrogen";
    private const string Mixtures = "Methane[0.7]&n-Butane[0.3];Ammonia[0.5]&Water[0.5];SRK::Ethane[0.4]&Propane[0.6]";

    [TestMethod]
    public void The_slope_is_the_derivative_of_the_own_pressure_curve()
    {
        foreach ((string name, FluidModel model, double temperature) in SaturatedStates($"{PureFluids};{Blends};{Mixtures}"))
        {
            foreach (int quality in new[] { 0, 1 })
            {
                double expected = SlopeWithTemperature(model, temperature, quality, P);
                double actual = model.StateAt(T, temperature, Q, quality)[Property.SaturationPressureSlope];

                Close.AssertAreClose(expected, actual, 2e-6, $"{name} at {temperature} K, quality {quality}");
            }
        }
    }

    /// <summary>For a pure fluid it does not matter how much has evaporated. For a blend it does.</summary>
    [TestMethod]
    public void The_slope_at_a_constant_quality_in_between()
    {
        foreach ((string name, FluidModel model, double temperature) in SaturatedStates($"{PureFluids};{Blends}"))
        {
            double pressure = model.StateAt(T, temperature, Q, 0).Pressure;
            foreach (double quality in new[] { 0.1, 0.6 })
            {
                double step = 1e-4 * pressure;
                double At(int steps) => model.StateAt(P, pressure + steps * step, Q, quality).Temperature;
                double expected = 12 * step / (8 * (At(1) - At(-1)) - (At(2) - At(-2)));

                Close.AssertAreClose(
                    expected, model.StateAt(P, pressure, Q, quality)[Property.SaturationPressureSlope], 2e-6, $"{name}, {quality}");
            }
        }
    }

    /// <summary>
    /// The heat capacity is T·ds/dT along the curve, which is dh/dT - v·dp/dT. The second form is used, because the components of a mixture
    /// have slightly different gas constants, so that its entropy is only consistent to about 5e-6.
    /// </summary>
    [TestMethod]
    public void The_heat_capacity_follows_the_enthalpy_along_the_curve()
    {
        foreach ((string name, FluidModel model, double temperature) in SaturatedStates($"{PureFluids};{Blends};{Mixtures}"))
        {
            foreach (int quality in new[] { 0, 1 })
            {
                FluidState state = model.StateAt(T, temperature, Q, quality);
                double expected = SlopeWithTemperature(model, temperature, quality, H)
                    - SlopeWithTemperature(model, temperature, quality, P) / state.MolarDensity;
                if (model is not MixtureModel)
                {
                    Assert.AreEqual(
                        expected, temperature * SlopeWithTemperature(model, temperature, quality, S),
                        1e-5 * state[Property.MolarIsobaricHeatCapacity], name);
                }

                Assert.AreEqual(
                    expected, state[Property.MolarSaturationHeatCapacity], 1e-5 * state[Property.MolarIsobaricHeatCapacity],
                    $"{name} at {temperature} K, quality {quality}");
                Close.AssertAreClose(
                    state[Property.MolarSaturationHeatCapacity] / model.MolarMass, state[Property.MassSaturationHeatCapacity], 1e-13);
            }

            if (model is not MixtureModel)
            {
                FluidState boiling = model.StateAt(P, model.StateAt(T, temperature, Q, 0).Pressure, Q, 0.5);
                Assert.ThrowsException<PropertyNotAvailableException>(() => boiling[Property.MolarSaturationHeatCapacity], name);
            }
        }
    }

    [TestMethod]
    public void Clapeyrons_equation_holds_for_pure_fluids()
    {
        foreach ((string name, FluidModel model, double temperature) in SaturatedStates(PureFluids))
        {
            FluidState liquid = model.StateAt(T, temperature, Q, 0);
            FluidState vapour = model.StateAt(T, temperature, Q, 1);
            FluidState boiling = model.StateAt(T, temperature, Q, 0.3);
            double heat = vapour[H] - liquid[H];

            foreach (FluidState state in new[] { liquid, vapour, boiling })
            {
                Close.AssertAreClose(heat, state[Property.MolarHeatOfVaporisation], 1e-9, name);
                Close.AssertAreClose(heat, state[Property.MolarHeatOfVaporisationAtConstantTemperature], 1e-9, name);
                Close.AssertAreClose(heat / model.MolarMass, state.MassHeatOfVaporisation, 1e-9, name);
                Close.AssertAreClose(
                    heat / (temperature * (1 / vapour.MolarDensity - 1 / liquid.MolarDensity)),
                    state[Property.SaturationPressureSlope], 1e-6, name);
            }
        }
    }

    [TestMethod]
    public void The_two_heats_of_vaporisation_of_mixtures_and_blends()
    {
        foreach ((string name, FluidModel model, double temperature) in SaturatedStates($"{Blends};{Mixtures}"))
        {
            double pressure = model.StateAt(T, temperature, Q, 0).Pressure;
            double atPressure = model.StateAt(P, pressure, Q, 1)[H] - model.StateAt(P, pressure, Q, 0)[H];
            double atTemperature = model.StateAt(T, temperature, Q, 1)[H] - model.StateAt(T, temperature, Q, 0)[H];

            FluidState bubble = model.StateAt(T, temperature, Q, 0);
            Close.AssertAreClose(atPressure, bubble[Property.MolarHeatOfVaporisation], 1e-7, name);
            Close.AssertAreClose(atTemperature, bubble[Property.MolarHeatOfVaporisationAtConstantTemperature], 1e-7, name);
            Close.AssertAreClose(
                atPressure, model.StateAt(P, pressure, Q, 0.4)[Property.MolarHeatOfVaporisation], 1e-7, name);
            Close.AssertAreClose(
                atTemperature,
                model.StateAt(T, temperature, Q, 1)[Property.MolarHeatOfVaporisationAtConstantTemperature], 1e-7, name);
            Close.AssertAreClose(
                atTemperature / model.MolarMass, bubble[Property.MassHeatOfVaporisationAtConstantTemperature], 1e-7, name);
        }
    }

    /// <summary>
    /// The heat exists only where both a bubble point and a dew point have the pressure or the temperature. At 340 K, this mixture still
    /// condenses, but it has no bubble point.
    /// </summary>
    [TestMethod]
    public void A_mixture_without_a_bubble_point_has_no_heat_of_vaporisation()
    {
        FluidState dew = Fluid.Load("Methane[0.7]&n-Butane[0.3]").StateAt(T, 340, Q, 1);

        Assert.ThrowsException<PropertyNotAvailableException>(
            () => dew[Property.MolarHeatOfVaporisationAtConstantTemperature]);
    }

    /// <summary>
    /// The bubble line of this mixture has its highest pressure at 310 K. The dew line does not reach the pressures next to it, so that
    /// the only state of quality 1 at the same pressure is one at 105 K, which is dense and has a lower enthalpy.
    /// </summary>
    [TestMethod]
    public void A_liquid_that_cannot_evaporate_completely_has_no_heat_of_vaporisation()
    {
        FluidState bubble = Fluid.Load("Methane[0.7]&n-Butane[0.3]").StateAt(T, 300, Q, 0);

        Assert.ThrowsException<PropertyNotAvailableException>(() => bubble[Property.MolarHeatOfVaporisation]);
        Assert.IsTrue(bubble[Property.MolarHeatOfVaporisationAtConstantTemperature] > 0);
    }

    /// <summary>At an azeotrope, both phases have the same composition, so that the mixture evaporates like a pure fluid.</summary>
    [TestMethod]
    public void At_an_azeotrope_both_heats_of_vaporisation_are_the_same()
    {
        MixtureModel model = (MixtureModel)Fluid.Load("CarbonDioxide[0.5]&Ethane[0.5]");
        double low = 0.5;
        double high = 0.9;
        for (int i = 0; i < 60; i++)
        {
            double middle = (low + high) / 2;
            bool isRicherVapour = VolatilityAt(middle) > 1;
            (low, high) = isRicherVapour ? (middle, high) : (low, middle);
        }

        MixtureState azeotrope = StateAt(low);
        Assert.AreEqual(1, azeotrope.KValueOf(0), 1e-7);
        Close.AssertAreClose(
            azeotrope[Property.MolarHeatOfVaporisation],
            azeotrope[Property.MolarHeatOfVaporisationAtConstantTemperature], 1e-6);

        double VolatilityAt(double fraction) => StateAt(fraction).RelativeVolatilityOf(0, 1);
        MixtureState StateAt(double fraction) =>
            model.WithComposition(new Composition(fraction, 1 - fraction)).StateAt(T, 250, Q, 0);
    }

    [TestMethod]
    [DataRow("Water")]
    [DataRow("R410A")]
    [DataRow("Methane[0.7]&n-Butane[0.3]")]
    [DataRow("PR::Propane")]
    [DataRow("PCSAFT::PROPANE")]
    [DataRow("IF97::Water")]
    public void A_single_phase_has_none_of_them(string name)
    {
        FluidState gas = Fluid.Load(name).StateAt(T, 480, P, 1e5);
        Property[] refused =
        [
            Property.MolarHeatOfVaporisation, Property.MassHeatOfVaporisation,
            Property.MolarHeatOfVaporisationAtConstantTemperature, Property.MassHeatOfVaporisationAtConstantTemperature,
            Property.SaturationPressureSlope, Property.MolarSaturationHeatCapacity, Property.MassSaturationHeatCapacity,
        ];

        foreach (Property property in refused)
        {
            Assert.ThrowsException<PropertyNotAvailableException>(() => gas[property], $"{property} of {name}");
        }
    }

    /// <summary>In equilibrium, the K value is the quotient of the fugacity coefficients.</summary>
    [TestMethod]
    [DataRow("Methane[0.7]&n-Butane[0.3]", 260)]
    [DataRow("Ammonia[0.5]&Water[0.5]", 350)]
    [DataRow("SRK::Methane[0.3]&Ethane[0.3]&Propane[0.4]", 220)]
    public void K_values_belong_to_the_fugacity_coefficients(string name, double temperature)
    {
        MixtureState state = ((MixtureModel)Fluid.Load(name)).StateAt(T, temperature, Q, 0.5);
        int count = state.Model.Components.Count;
        for (int i = 0; i < count; i++)
        {
            double expected = state.Liquid!.FugacityCoefficientOf(i) / state.Vapour!.FugacityCoefficientOf(i);
            Close.AssertAreClose(expected, state.KValueOf(i), 1e-7, $"{name}, {i}");
            Close.AssertAreClose(state.KValueOf(i) / state.KValueOf(0), state.RelativeVolatilityOf(i, 0), 1e-14, name);
        }

        Assert.IsTrue(state.RelativeVolatilityOf(0, count - 1) > 1, name);
    }

    [TestMethod]
    public void Without_two_phases_or_without_the_component_there_is_no_K_value()
    {
        MixtureModel model = ((MixtureModel)Fluid.Load("Methane[0.6]&n-Butane[0.3]&Ethane[0.1]"))
            .WithComposition(new Composition(0.7, 0.3, 0));
        MixtureState gas = model.StateAt(T, 400, P, 1e5);
        MixtureState boiling = model.StateAt(T, 260, Q, 0.5);

        Assert.ThrowsException<PropertyNotAvailableException>(() => gas.KValueOf(0));
        Assert.ThrowsException<PropertyNotAvailableException>(() => boiling.KValueOf(2));
        Assert.ThrowsException<PropertyNotAvailableException>(() => boiling.RelativeVolatilityOf(0, 2));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => boiling.KValueOf(3));
    }

    /// <summary>The five-point formula along the saturation curve.</summary>
    private static double SlopeWithTemperature(FluidModel model, double temperature, int quality, Property property)
    {
        double step = 1e-4 * temperature;
        double At(int steps) => model.StateAt(T, temperature + steps * step, Q, quality)[property];
        return (8 * (At(1) - At(-1)) - (At(2) - At(-2))) / (12 * step);
    }

    /// <summary>Temperatures from 65 % to 95 % of the critical one, where the fluid is not frozen.</summary>
    private static IEnumerable<(string Name, FluidModel Model, double Temperature)> SaturatedStates(string names)
    {
        foreach (string name in names.Split(';'))
        {
            FluidModel model = Fluid.Load(name);
            double critical = Fluid.Load(name.Split("::")[^1]).Constant(Property.ReducingTemperature);
            for (double reduced = 0.65; reduced < 0.96; reduced += 0.05)
            {
                if (model is MixtureModel || reduced * critical > model.Constant(Property.TriplePointTemperature) + 1)
                {
                    yield return (name, model, reduced * critical);
                }
            }
        }
    }
}
