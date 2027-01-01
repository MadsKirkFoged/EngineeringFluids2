using CoolPropSharp.Tests.Mixtures.Equilibrium;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.AmmoniaWater;

/// <summary>Checks what <see cref="AmmoniaWaterModel"/> adds to its equation: limits, curves and states of all kinds.</summary>
[TestClass]
public sealed class AmmoniaWaterModelTests
{
    [TestMethod]
    public void A_mass_fraction_is_converted()
    {
        AmmoniaWaterModel model = AmmoniaWaterModel.CreateFromMassFraction(0.25);

        double ammonia = model.Composition[0] * 0.01703026;
        double water = model.Composition[1] * 0.018015268;
        Assert.AreEqual(0.25, ammonia / (ammonia + water), 1e-15);
        Assert.AreEqual("Ammonia", model.Components[0]);
    }

    [TestMethod]
    [DataRow(-0.1)]
    [DataRow(1.1)]
    [DataRow(double.NaN)]
    public void An_impossible_fraction_is_refused(double fraction)
    {
        Assert.ThrowsException<ArgumentException>(() => AmmoniaWaterModel.Create(fraction));
        Assert.ThrowsException<ArgumentException>(() => AmmoniaWaterModel.CreateFromMassFraction(fraction));
    }

    [TestMethod]
    public void The_limits_are_those_of_the_publication()
    {
        AmmoniaWaterModel model = AmmoniaWaterModel.Create(0.5);

        Assert.AreEqual(193.549, model.Constant(Property.MinimumTemperature));
        Assert.AreEqual(700, model.Constant(Property.MaximumTemperature));
        Assert.AreEqual(40e6, model.Constant(Property.MaximumPressure));
        Assert.AreEqual(8.314471, model.Constant(Property.GasConstant));
    }

    /// <summary>A mixture has a triple line instead of a point. The average of the pure fluids would contradict it.</summary>
    [TestMethod]
    [DataRow(Property.TriplePointTemperature)]
    [DataRow(Property.TriplePointPressure)]
    [DataRow(Property.MinimumPressure)]
    public void There_is_no_triple_point(Property property) =>
        Assert.ThrowsException<PropertyNotAvailableException>(() => AmmoniaWaterModel.Create(0.5).Constant(property));

    [TestMethod]
    public void The_description_names_the_publications()
    {
        FluidDescription description = AmmoniaWaterModel.Create(0.5).Description;

        Assert.IsFalse(description.IsPure);
        Assert.AreEqual(
            new FluidReferences
            {
                EquationOfState = "TillnerRoth-JPCRD-1998",
                Viscosity = "Yang-IJT-2022",
                ThermalConductivity = "Shamsetdinov-IJR-2013",
            },
            description.References);
    }

    [TestMethod]
    [DataRow(Property.FlammabilityHazard)]
    [DataRow(Property.HealthHazard)]
    [DataRow(Property.PhysicalHazard)]
    public void The_hazard_classes_are_those_of_ammonia(Property property) => Assert.AreEqual(
        Fluid.LoadPure("Ammonia").Constant(property), AmmoniaWaterModel.Create(0.5).Constant(property));

    /// <summary>The coefficients were fitted with this gas constant and give wrong pressures with another one.</summary>
    [TestMethod]
    public void The_gas_constant_cannot_be_changed()
    {
        AmmoniaWaterModel model = AmmoniaWaterModel.Create(
            0.5, new MixtureOptions { UseUniversalGasConstant = true, UniversalGasConstant = 8.5 });

        Assert.AreEqual(8.314471, model.Constant(Property.GasConstant));
        Assert.AreEqual(8.314471, model.WithComposition(new Composition(1, 0)).Constant(Property.GasConstant));
    }

    /// <summary>There is no equation for it, and an estimate from the pure fluids would be far off.</summary>
    [TestMethod]
    public void There_is_no_surface_tension()
    {
        MixtureState liquid = AmmoniaWaterModel.Create(0.3).StateAt(Property.Temperature, 300, Property.Pressure, 1e6);

        Assert.ThrowsException<PropertyNotAvailableException>(() => liquid[Property.SurfaceTension]);
    }

    [TestMethod]
    [DataRow(0.0001)]
    [DataRow(0.1)]
    [DataRow(0.3)]
    [DataRow(0.5)]
    [DataRow(0.7)]
    [DataRow(0.9)]
    [DataRow(0.99)]
    [DataRow(0.9999)]
    public void Every_composition_has_an_envelope_with_a_critical_point(double ammonia)
    {
        AmmoniaWaterModel model = AmmoniaWaterModel.Create(ammonia);

        PhaseEnvelope envelope = model.CalculatePhaseEnvelope();
        CriticalPoint critical = model.FindCriticalPoints().Single(point => point.IsStable);

        // Below 1000 Pa the first liquid would be ice.
        Assert.IsTrue(envelope.Points.Min(point => point.Pressure) >= 999);
        Assert.IsTrue(critical.Temperature is > 405 and < 648);
        Assert.IsTrue(envelope.Points.Min(point => Math.Abs(point.Temperature / critical.Temperature - 1)) < 0.01);
    }

    [TestMethod]
    [DataRow(10, 1000)]
    [DataRow(1e5, 1e5)]
    public void An_envelope_starts_at_the_chosen_pressure_but_not_below_1000_Pa(double chosen, double expected)
    {
        var options = new MixtureOptions { EnvelopeStartingPressure = chosen };

        PhaseEnvelope envelope = AmmoniaWaterModel.Create(0.5, options).CalculatePhaseEnvelope();

        Close.AssertAreClose(expected, envelope.Points.Min(point => point.Pressure), 1e-6);
    }

    /// <summary>At 230 K the first liquid would be almost pure water, 43 K below its freezing point.</summary>
    [TestMethod]
    public void A_missing_dew_point_is_explained()
    {
        var error = Assert.ThrowsException<SolutionNotFoundException>(
            () => AmmoniaWaterModel.Create(0.5).StateAt(Property.Temperature, 230, Property.MolarQuality, 1));

        StringAssert.Contains(error.Message, "its equation has no liquid");
    }

    /// <summary>Hardly boiling, half evaporated and almost dry, from very little to very much ammonia.</summary>
    [TestMethod]
    [DataRow(0.001, 1e5)]
    [DataRow(0.05, 1e4)]
    [DataRow(0.3, 1e6)]
    [DataRow(0.5, 1e5)]
    [DataRow(0.7, 5e6)]
    [DataRow(0.95, 2e6)]
    [DataRow(0.999, 1e6)]
    public void Two_phases_are_in_equilibrium(double ammonia, double pressure)
    {
        AmmoniaWaterModel model = AmmoniaWaterModel.Create(ammonia);
        foreach (double quality in (double[])[0.001, 0.5, 0.98])
        {
            MixtureState state = model.StateAt(Property.Pressure, pressure, Property.MolarQuality, quality);

            EquilibriumAssert.IsEquilibrium(state);
            EquilibriumAssert.IsStable(state.Liquid!);
            Assert.IsTrue(state.Vapour!.Model.Composition[0] > ammonia);
        }
    }

    /// <summary>
    /// The equation without water is that of 1993, and differs a little from the newer one for pure ammonia. The equation
    /// without ammonia is IAPWS-95 with another ideal gas.
    /// </summary>
    [TestMethod]
    [DataRow("Water", 0.0, 350, 2e-5)]
    [DataRow("Water", 0.0, 646.45, 2e-4)]
    [DataRow("Ammonia", 1.0, 350, 5e-4)]
    public void A_mixture_with_one_component_is_close_to_the_pure_fluid(
        string name, double ammonia, double temperature, double tolerance)
    {
        MixtureState mixture = AmmoniaWaterModel.Create(ammonia)
            .StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);
        PureFluidState pure = Fluid.LoadPure(name).StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);

        Close.AssertAreClose(pure.Pressure, mixture.Pressure, tolerance);
        Close.AssertAreClose(pure.MassDensity, mixture.MassDensity, tolerance);
    }

    /// <summary>
    /// A single component never has two phases at a given temperature and pressure, so the usual search from inside finds nothing.
    /// </summary>
    [TestMethod]
    [DataRow(0.0, 647.096, 22.064e6)]
    [DataRow(1.0, 405.40, 11.36e6)]
    public void One_component_boils_up_to_its_critical_point(
        double ammonia, double criticalTemperature, double criticalPressure)
    {
        AmmoniaWaterModel model = AmmoniaWaterModel.Create(ammonia);
        foreach (double quality in (double[])[0, 0.5, 1])
        {
            MixtureState warm = model.StateAt(
                Property.Temperature, 0.999 * criticalTemperature, Property.MolarQuality, quality);
            MixtureState compressed = model.StateAt(
                Property.Pressure, 0.999 * criticalPressure, Property.MolarQuality, quality);

            Assert.IsTrue(warm.Liquid!.MolarDensity > 1.1 * warm.Vapour!.MolarDensity);
            Assert.IsTrue(compressed.Liquid!.MolarDensity > 1.1 * compressed.Vapour!.MolarDensity);
            EquilibriumAssert.IsEquilibrium(warm);
            EquilibriumAssert.IsEquilibrium(compressed);
        }
    }

    /// <summary>
    /// The pure components must have the equation of the mixture. With the newer one for ammonia, the volume of mixing would not
    /// vanish together with the amount of water.
    /// </summary>
    [TestMethod]
    public void Mixing_releases_heat_and_almost_pure_ammonia_has_no_excess()
    {
        double HeatOf(double ammonia) => ExcessOf(ammonia).MolarEnthalpy;

        Assert.IsTrue(HeatOf(0.5) is < -3000 and > -6000);
        Assert.AreEqual(0, HeatOf(1 - 1e-7), 1e-2);
        Assert.AreEqual(0, ExcessOf(1 - 1e-7).MolarVolume, 1e-11);

        static ExcessProperties ExcessOf(double ammonia) => AmmoniaWaterModel.Create(ammonia)
            .StateAt(Property.Temperature, 300, Property.Pressure, 2e6).CalculateExcessProperties();
    }
}
