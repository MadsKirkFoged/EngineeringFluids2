using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>Checks <see cref="MultiFluidModel"/> and its states of one phase.</summary>
[TestClass]
public sealed class MultiFluidModelTests
{
    private static readonly MultiFluidModel s_naturalGas =
        MultiFluidModel.Create(["Methane", "Ethane", "n-Propane"], new Composition(0.7, 0.2, 0.1));

    private static MixtureState GasAt(MixtureModel model, double temperature, double pressure) =>
        model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure, Phase.Gas);

    [TestMethod]
    public void A_natural_gas_has_the_properties_of_the_original()
    {
        // Recorded from the CoolProp 8.1.0 DLL.
        MixtureState state = GasAt(s_naturalGas, 300, 5e6);

        AssertRelative(2447.3867904782155, state.MolarDensity, 1e-12);
        AssertRelative(343.39571830818886, state.SpeedOfSound, 1e-12);
        AssertRelative(57.06319944862507, state[Property.MolarIsobaricHeatCapacity], 1e-12);
        AssertRelative(15519.694660861855, state[Property.MolarEnthalpy], 1e-12);
        AssertRelative(78.63662494133824, state[Property.MolarEntropy], 1e-12);
    }

    [TestMethod]
    public void A_predefined_refrigerant_blend_has_the_density_of_the_original()
    {
        // Recorded from the CoolProp 8.1.0 DLL for R410A.mix.
        MultiFluidModel blend = MultiFluidModel.Create(["R32", "R125"], new Composition(0.697614699375863, 0.302385300624138));

        AssertRelative(40.60488486848982, GasAt(blend, 300, 1e5).MolarDensity, 1e-11);
    }

    [TestMethod]
    public void The_order_of_the_inputs_and_their_basis_do_not_matter()
    {
        MixtureState expected = GasAt(s_naturalGas, 300, 5e6);

        MixtureState state = s_naturalGas.StateAt(
            Property.MassDensity, expected.MassDensity, Property.Temperature, 300, Phase.Gas);

        AssertRelative(5e6, state.Pressure, 1e-12);
        AssertRelative(expected.MolarDensity, state.MolarDensity, 1e-15);
        Assert.AreEqual(Phase.Gas, state.Phase);
        Assert.IsNull(state.VapourQuality);
        Assert.IsNull(state.Liquid);
    }

    [TestMethod]
    [DataRow(300.0, 5e6)]
    [DataRow(420.0, 3e7)]
    [DataRow(280.0, 1e3)]
    public void The_properties_of_a_state_obey_the_laws_of_thermodynamics(double temperature, double pressure)
    {
        MixtureState state = GasAt(s_naturalGas, temperature, pressure);
        double rt = s_naturalGas.Constant(Property.GasConstant) * temperature;
        double Derivative(Property of, Property by, Property constant) => state.PartialDerivative(of, by, constant);

        Assert.AreEqual(pressure, state.Pressure);
        Assert.AreEqual(pressure / (state.MolarDensity * rt), state[Property.CompressibilityFactor], 1e-12);
        AssertRelative(
            state[Property.MolarIsobaricHeatCapacity],
            Derivative(Property.MolarEnthalpy, Property.Temperature, Property.Pressure),
            1e-10);
        AssertRelative(
            -state[Property.MolarEntropy],
            Derivative(Property.MolarGibbsEnergy, Property.Temperature, Property.Pressure),
            1e-10);
        Assert.AreEqual(
            state[Property.MolarGibbsEnergy] / rt, Sum(s_naturalGas, state.ChemicalPotentialOf) / rt, 1e-11);
    }

    [TestMethod]
    public void The_fugacity_of_a_component_approaches_its_partial_pressure_in_a_thin_gas()
    {
        MixtureState state = GasAt(s_naturalGas, 300, 1);

        for (int i = 0; i < 3; i++)
        {
            Assert.AreEqual(1, state.FugacityCoefficientOf(i), 1e-6);
            Assert.AreEqual(s_naturalGas.Composition[i], state.FugacityOf(i), 1e-6);
        }
    }

    [TestMethod]
    public void The_chemical_potential_gives_the_entropy_and_the_volume_of_a_component()
    {
        // mu_i(T, p) has the slopes -s_i and v_i. Their sums are the entropy and the volume of the mixture.
        const double T = 300;
        const double P = 5e6;
        // With the universal gas constant this is only true within a millionth, because the ideal parts of the components
        // have slightly older gas constants of their own.
        var options = new MixtureOptions { UseUniversalGasConstant = false };
        MultiFluidModel mixture = MultiFluidModel.Create(s_naturalGas.Components, s_naturalGas.Composition, options);
        double SumAt(double t, double p) => Sum(mixture, GasAt(mixture, t, p).ChemicalPotentialOf);

        MixtureState state = GasAt(mixture, T, P);

        AssertRelative(-state[Property.MolarEntropy], (SumAt(T + 0.01, P) - SumAt(T - 0.01, P)) / 0.02, 1e-7);
        AssertRelative(1 / state.MolarDensity, (SumAt(T, P + 100) - SumAt(T, P - 100)) / 200, 1e-7);
    }

    [TestMethod]
    [DataRow(Property.SecondVirialCoefficient, 1)]
    [DataRow(Property.ThirdVirialCoefficient, 2)]
    public void The_virial_coefficients_describe_a_thin_gas(Property coefficient, int order)
    {
        // Z = 1 + B·rho + C·rho² + ...
        double ZAt(double density) => s_naturalGas
            .StateAt(Property.Temperature, 300, Property.MolarDensity, density, Phase.Gas)
            [Property.CompressibilityFactor];

        MixtureState state = GasAt(s_naturalGas, 300, 1e5);
        double expected = order == 1
            ? (4 * (ZAt(0.5) - 1) - (ZAt(1) - 1)) / 1
            : (ZAt(40) - 1 - 40 * state[Property.SecondVirialCoefficient]) / 1600;

        AssertRelative(expected, state[coefficient], order == 1 ? 1e-6 : 0.01);
    }

    [TestMethod]
    public void A_mixture_with_an_absent_component_is_the_mixture_of_the_others()
    {
        MultiFluidModel withAbsent = MultiFluidModel.Create(
            ["Methane", "Hydrogen", "Ethane", "Water", "n-Propane"], new Composition(0.7, 0, 0.2, 0, 0.1));
        MixtureState state = GasAt(withAbsent, 300, 5e6);
        MixtureState expected = GasAt(s_naturalGas, 300, 5e6);

        AssertRelative(expected.MolarDensity, state.MolarDensity, 1e-14);
        AssertRelative(expected[Property.MolarEntropy], state[Property.MolarEntropy], 1e-13);
        AssertRelative(expected.FugacityOf(2), state.FugacityOf(4), 1e-13);
        AssertRelative(expected.ChemicalPotentialOf(1), state.ChemicalPotentialOf(2), 1e-13);

        Assert.AreEqual(0, state.FugacityOf(1));
        Assert.IsTrue(state.FugacityCoefficientOf(1) > 1, "Hydrogen is less attracted than an ideal gas.");
        Assert.ThrowsException<PropertyNotAvailableException>(() => state.ChemicalPotentialOf(1));
    }

    [TestMethod]
    public void The_estimate_for_transport_properties_is_that_of_the_original()
    {
        // Recorded from the CoolProp 8.1.0 DLL.
        MultiFluidModel mixture = MultiFluidModel.Create(["Methane", "n-Propane"], new Composition(0.5, 0.5));
        MixtureState state = mixture.StateAt(
            Property.Temperature, 300, Property.MolarDensity, 40.25268814970918, Phase.Gas);

        AssertRelative(9.5535438163054026e-6, state.Viscosity, 1e-12);
        AssertRelative(0.02645363311634541, state.ThermalConductivity, 1e-12);
        AssertRelative(
            state.MassIsobaricHeatCapacity * state.Viscosity / state.ThermalConductivity,
            state[Property.PrandtlNumber],
            1e-14);
    }

    [TestMethod]
    public void A_component_that_would_boil_has_its_saturation_pressure_in_the_estimate_of_the_viscosity()
    {
        // Recorded from the CoolProp 8.1.0 DLL. The viscosity of hydrogen sulfide depends on the pressure, and at this density
        // pure hydrogen sulfide would be a mixture of liquid and vapour.
        MixtureState state = MultiFluidModel.Create(["Methane", "HydrogenSulfide"], new Composition(0.5, 0.5))
            .StateAt(Property.Temperature, 250, Property.MolarDensity, 1000, Phase.Gas);

        AssertRelative(1.0597789184875204E-05, state.Viscosity, 1e-12);
    }



    [TestMethod]
    public void Constants_of_the_range_are_averages_over_the_components()
    {
        PureFluidModel[] pure = [.. s_naturalGas.Components.Select(name => Fluid.LoadPure(name))];
        foreach (Property property in (Property[])[
            Property.MolarMass, Property.TriplePointTemperature, Property.TriplePointPressure,
            Property.MaximumTemperature, Property.MaximumPressure])
        {
            double expected = s_naturalGas.Composition.Average(i => pure[i].Constant(property));
            AssertRelative(expected, s_naturalGas.Constant(property), 1e-14);
        }

        Assert.AreEqual(pure[0].Constant(Property.FlammabilityHazard), s_naturalGas.Constant(Property.FlammabilityHazard));
    }

    [TestMethod]
    [DataRow(Property.AcentricFactor)]
    [DataRow(Property.ReducingPressure)]
    [DataRow(Property.OzoneDepletionPotential)]
    [DataRow(Property.MolarEnthalpy)]
    public void Constants_that_a_mixture_does_not_have_are_refused(Property property)
    {
        Assert.ThrowsException<PropertyNotAvailableException>(() => s_naturalGas.Constant(property));
    }

    [TestMethod]
    public void The_gas_constant_can_be_the_average_of_the_components()
    {
        var options = new MixtureOptions { UseUniversalGasConstant = false };
        MultiFluidModel mixture = MultiFluidModel.Create(["Nitrogen", "Argon"], new Composition(0.4, 0.6), options);

        double expected = 0.4 * Fluid.LoadPure("Nitrogen").Constant(Property.GasConstant)
            + 0.6 * Fluid.LoadPure("Argon").Constant(Property.GasConstant);

        AssertRelative(expected, mixture.Constant(Property.GasConstant), 1e-15);
    }

    [TestMethod]
    public void Another_composition_and_another_interaction_give_new_models()
    {
        MultiFluidModel leaner = s_naturalGas.WithComposition(new Composition(0.9, 0.05, 0.05));
        BinaryInteraction pair = leaner.InteractionBetween(0, 2);
        MultiFluidModel changed = leaner.WithInteraction(2, 0, pair.Reversed() with { TemperatureGamma = 1.2 });

        Assert.AreEqual(0.7, s_naturalGas.Composition[0]);
        Assert.AreEqual("Methane[0.9]&Ethane[0.05]&n-Propane[0.05]", leaner.Name);
        Assert.AreEqual(1.2, changed.InteractionBetween(0, 2).TemperatureGamma);
        AssertRelative(pair.TemperatureBeta, changed.InteractionBetween(0, 2).TemperatureBeta, 1e-15);
        Assert.AreEqual(pair.TemperatureGamma, leaner.InteractionBetween(0, 2).TemperatureGamma);
        Assert.IsTrue(
            changed.Constant(Property.ReducingTemperature) > leaner.Constant(Property.ReducingTemperature));
    }

    [TestMethod]
    public void Interactions_that_make_no_sense_are_refused()
    {
        BinaryInteraction pair = s_naturalGas.InteractionBetween(0, 1);

        Assert.ThrowsException<ArgumentException>(() => s_naturalGas.InteractionBetween(1, 1));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => s_naturalGas.InteractionBetween(0, 3));
        Assert.ThrowsException<ArgumentException>(
            () => s_naturalGas.WithInteraction(0, 1, pair with { VolumeBeta = 0 }));
        Assert.ThrowsException<ArgumentException>(
            () => s_naturalGas.WithInteraction(0, 1, pair with { DepartureFunction = "Unknown" }));
    }

    /// <summary>A record writes its numbers in the language of the user, so it must not be a part of a message.</summary>
    [TestMethod]
    public void The_refusal_of_an_interaction_does_not_depend_on_the_language_of_the_user()
    {
        BinaryInteraction impossible = s_naturalGas.InteractionBetween(0, 1) with { TemperatureBeta = -0.25 };
        CultureInfo usual = CultureInfo.CurrentCulture;
        var withDecimalComma = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        withDecimalComma.NumberFormat.NumberDecimalSeparator = ",";
        try
        {
            CultureInfo.CurrentCulture = withDecimalComma;

            var error = Assert.ThrowsException<ArgumentException>(() => s_naturalGas.WithInteraction(0, 1, impossible));

            StringAssert.Contains(error.Message, "-0.25");
        }
        finally
        {
            CultureInfo.CurrentCulture = usual;
        }
    }

    [TestMethod]
    public void A_mixture_that_cannot_be_described_is_refused()
    {
        var half = new Composition(0.5, 0.5);

        Assert.ThrowsException<UnknownFluidException>(() => MultiFluidModel.Create(["Methane", "Unobtainium"], half));
        Assert.ThrowsException<UnknownFluidException>(() => MultiFluidModel.Create(["Methane", "CH4"], half));
        Assert.ThrowsException<ArgumentException>(() => MultiFluidModel.Create(["Methane"], half));
        Assert.ThrowsException<ArgumentException>(() => s_naturalGas.WithComposition(half));
    }

    [TestMethod]
    public void Inputs_that_do_not_describe_a_state_are_refused()
    {
        Assert.ThrowsException<OutOfRangeException>(() => GasAt(s_naturalGas, -1, 1e5));
        Assert.ThrowsException<OutOfRangeException>(() => GasAt(s_naturalGas, 300, double.NaN));
        Assert.ThrowsException<OutOfRangeException>(() => s_naturalGas.StateAt(
            Property.Temperature, 300, Property.MolarDensity, 40, Phase.TwoPhase));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => GasAt(s_naturalGas, 300, 1e5).FugacityOf(3));
    }

    [TestMethod]
    public void A_single_phase_has_no_quality_and_no_surface_tension()
    {
        MixtureState state = GasAt(s_naturalGas, 300, 1e5);

        foreach (Property property in (Property[])[
            Property.MolarQuality, Property.MassQuality, Property.SurfaceTension])
        {
            Assert.ThrowsException<PropertyNotAvailableException>(() => state[property]);
        }
    }

    private static double Sum(MixtureModel model, Func<int, double> ofComponent) => model.Composition.Average(ofComponent);

    private static void AssertRelative(double expected, double actual, double tolerance) =>
        Assert.AreEqual(expected, actual, tolerance * Math.Abs(expected));
}
