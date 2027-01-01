using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Transport;

/// <summary>Checks viscosity and thermal conductivity from the residual entropy as properties of a mixture.</summary>
[TestClass]
public sealed class MixtureTransportTests
{
    private static readonly MixtureOptions s_newer = new() { UseNewerTransportModels = true };

    private static readonly Configuration s_configuration = new() { UseNewerTransportModels = true };

    private static readonly Property[] s_transport = [Property.Viscosity, Property.ThermalConductivity];

    /// <summary>Refrigerant blends that also have correlations of their own as if they were one fluid. By mass.</summary>
    public static IEnumerable<object[]> Blends =>
    [
        ["R410A", new[] { "R32", "R125" }, new[] { 0.5, 0.5 }],
        ["R407C", new[] { "R32", "R125", "R134a" }, new[] { 0.23, 0.25, 0.52 }],
        ["R404A", new[] { "R125", "R134a", "R143a" }, new[] { 0.44, 0.04, 0.52 }],
        ["R507A", new[] { "R125", "R143a" }, new[] { 0.5, 0.5 }],
    ];

    /// <summary>
    /// The correlations of the blends know nothing of an enhancement near the critical point, so the conductivity of the vapour is only
    /// compared where it is small. At 0.6 T_c, below 220 K, they are more than 10 % lower than the correlations of the components
    /// suggest. The publications state deviations from measurements of 1 % to 8 % for the pairs of these refrigerants.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(Blends))]
    public void A_blend_agrees_with_its_own_correlations(string blend, string[] names, double[] masses)
    {
        PureFluidModel reference = Fluid.LoadPure(blend);
        MultiFluidModel mixture = BlendOf(names, masses, s_newer);
        double critical = reference.Constant(Property.CriticalTemperature);
        foreach (double reduced in (double[])[0.6, 0.7, 0.8, 0.9, 0.95])
        {
            foreach (int quality in (int[])[0, 1])
            {
                PureFluidState expected = reference.StateAt(
                    Property.Temperature, reduced * critical, Property.MolarQuality, quality);
                MixtureState actual = mixture.StateAt(
                    Property.Temperature, reduced * critical, Property.MolarQuality, quality);

                string where = $"{blend} at {reduced} T_c, quality {quality}";
                bool isLiquid = quality == 0;
                Close.AssertAreClose(expected.Viscosity, actual.Viscosity, isLiquid ? 0.12 : 0.085, where);
                if (isLiquid || reduced is 0.7 or 0.8)
                {
                    Close.AssertAreClose(
                        expected.ThermalConductivity, actual.ThermalConductivity, isLiquid ? 0.085 : 0.11, where);
                }
            }
        }
    }

    /// <summary>In colder liquids the estimate is off by up to 130 % or has no value.</summary>
    [TestMethod]
    public void Liquid_blends_are_described_better_than_with_the_estimate_of_the_original()
    {
        var newer = new List<double>();
        var older = new List<double>();
        foreach (object[] blend in Blends)
        {
            PureFluidModel reference = Fluid.LoadPure((string)blend[0]);
            foreach (double reduced in (double[])[0.8, 0.9])
            {
                double temperature = reduced * reference.Constant(Property.CriticalTemperature);
                double expected = LiquidOf(reference, temperature)[Property.ThermalConductivity];
                newer.Add(DeviationOf(s_newer));
                older.Add(DeviationOf(MixtureOptions.Default));

                double DeviationOf(MixtureOptions options) => Math.Abs(
                    BlendOf((string[])blend[1], (double[])blend[2], options)
                        .StateAt(Property.Temperature, temperature, Property.MolarQuality, 0).ThermalConductivity / expected - 1);
            }
        }

        Assert.IsTrue(newer.Average() < 0.03, $"{newer.Average()}");
        Assert.IsTrue(newer.Average() < 0.2 * older.Average(), $"{newer.Average()} and {older.Average()}");
    }

    [TestMethod]
    [DataRow("HEOS")]
    [DataRow("GERG2004")]
    [DataRow("GERG2008")]
    public void Both_phases_of_a_boiling_mixture_have_values_but_not_the_whole(string model)
    {
        MixtureState boiling = Load($"{model}::Methane[0.4]&n-Hexane[0.6]")
            .StateAt(Property.Temperature, 300, Property.MolarQuality, 0.4);

        foreach (Property property in s_transport)
        {
            Assert.IsTrue(boiling.Liquid![property] > 2 * boiling.Vapour![property]);
            Assert.ThrowsException<PropertyNotAvailableException>(() => boiling[property]);
        }

        MixtureState liquid = boiling.Liquid!;
        Close.AssertAreClose(
            liquid.MassIsobaricHeatCapacity * liquid.Viscosity / liquid.ThermalConductivity,
            liquid[Property.PrandtlNumber],
            1e-14);
    }

    /// <summary>GERG-2008 has nearly the same density and entropy as the general equation, so the method must agree too.</summary>
    [TestMethod]
    public void The_equations_for_natural_gas_give_the_values_of_the_general_one()
    {
        const string Gas = "Methane[0.9]&Ethane[0.05]&Nitrogen[0.03]&CarbonDioxide[0.02]";
        MixtureState expected = Load($"HEOS::{Gas}").StateAt(Property.Temperature, 300, Property.Pressure, 8e6);

        foreach (string model in (string[])["GERG2004", "GERG2008"])
        {
            MixtureState state = Load($"{model}::{Gas}").StateAt(Property.Temperature, 300, Property.Pressure, 8e6);

            Close.AssertAreClose(expected.Viscosity, state.Viscosity, 1e-3);
            Close.AssertAreClose(expected.ThermalConductivity, state.ThermalConductivity, 2e-3);
        }
    }

    [TestMethod]
    public void The_order_of_the_components_does_not_matter()
    {
        MixtureState one = StateOf(["Methane", "Ethane", "CarbonDioxide"], [0.5, 0.2, 0.3]);
        MixtureState other = StateOf(["CarbonDioxide", "Methane", "Ethane"], [0.3, 0.5, 0.2]);

        foreach (Property property in s_transport)
        {
            Close.AssertAreClose(one[property], other[property], 1e-11);
        }
    }

    /// <summary>R1243zf has no parameters. That only matters if there is some of it.</summary>
    [TestMethod]
    public void An_absent_component_does_not_change_anything()
    {
        MixtureOptions options = s_newer with { EstimateForUnknownPairs = InteractionEstimate.Linear };
        MixtureState expected = StateOf(["Methane", "Ethane"], [0.4, 0.6], options);
        MixtureState state = StateOf(["Methane", "R1243zf", "Ethane"], [0.4, 0, 0.6], options);
        MixtureState present = StateOf(["Methane", "R1243zf", "Ethane"], [0.4, 0.01, 0.59], options);

        foreach (Property property in s_transport)
        {
            Close.AssertAreClose(expected[property], state[property], 1e-12);
            var error = Assert.ThrowsException<PropertyNotAvailableException>(() => present[property]);
            StringAssert.Contains(error.Message, "R1243zf");
        }
    }

    [TestMethod]
    public void The_values_approach_those_of_a_component_alone()
    {
        foreach (double pressure in (double[])[1e3, 2e7])
        {
            MixtureState alone = StateOf(["n-Propane", "n-Butane"], [1, 0], pressure: pressure);
            MixtureState almost = StateOf(["n-Propane", "n-Butane"], [1 - 1e-7, 1e-7], pressure: pressure);

            foreach (Property property in s_transport)
            {
                Close.AssertAreClose(alone[property], almost[property], 1e-6);
            }
        }
    }

    /// <summary>
    /// In a thin gas the density must not matter. The viscosities of nitrogen, argon and their mixtures are known within 1 %, and the
    /// value of the mixture has to lie between them.
    /// </summary>
    [TestMethod]
    public void A_thin_gas_has_a_limit()
    {
        MixtureState thin = StateOf(["Nitrogen", "Argon"], [0.5, 0.5], pressure: 1);
        MixtureState thinner = StateOf(["Nitrogen", "Argon"], [0.5, 0.5], pressure: 1e-3);

        foreach (Property property in s_transport)
        {
            Close.AssertAreClose(thinner[property], thin[property], 1e-6);
            double nitrogen = Fluid.LoadPure("Nitrogen").StateAt(Property.Temperature, 300, Property.Pressure, 1)[property];
            double argon = Fluid.LoadPure("Argon").StateAt(Property.Temperature, 300, Property.Pressure, 1)[property];
            Assert.IsTrue(thin[property] > Math.Min(nitrogen, argon) && thin[property] < Math.Max(nitrogen, argon));
        }
    }

    /// <summary>
    /// The curve of hydrogen was fitted to gas and to pure liquid hydrogen. Its value at the entropy of liquid methane is absurd. The
    /// viscosity of oxygen was only fitted to gas. That of nitrous oxide falls in the liquid and becomes negative.
    /// </summary>
    [TestMethod]
    [DataRow("Methane", "Hydrogen")]
    [DataRow("Nitrogen", "Oxygen")]
    [DataRow("Methane", "NitrousOxide")]
    public void A_state_beyond_the_measurements_of_a_component_is_refused(string name, string unknown)
    {
        MixtureOptions options = s_newer with { EstimateForUnknownPairs = InteractionEstimate.Linear };
        MixtureModel mixture = MultiFluidModel.Create([name, unknown], new Composition(0.8, 0.2), options);
        double boiling = 0.65 * Fluid.LoadPure(name).Constant(Property.CriticalTemperature);
        MixtureState liquid = mixture.StateAt(Property.Temperature, boiling, Property.Pressure, 3e7);
        MixtureState gas = mixture.StateAt(Property.Temperature, 300, Property.Pressure, 1e7);

        var error = Assert.ThrowsException<OutOfRangeException>(() => liquid.Viscosity);

        StringAssert.Contains(error.Message, unknown);
        Assert.IsTrue(gas.Viscosity is > 1e-5 and < 3e-5);
    }

    /// <summary>
    /// The conductivity of oxygen is known in the liquid too, only its viscosity is not. The latter has a small influence near the
    /// critical point, 154.6 K. The correlations of oxygen and air know the right values.
    /// </summary>
    [TestMethod]
    [DataRow("Oxygen", 110.0, 0.02)]
    [DataRow("Oxygen", 150.0, 0.03)]
    [DataRow("Air", 85.0, 0.02)]
    [DataRow("Air", 120.0, 0.02)]
    public void The_conductivity_is_known_where_only_the_viscosity_is_not(string name, double temperature, double tolerance)
    {
        double oxygen = name == "Air" ? 0.21 : 1;
        MixtureState liquid = MultiFluidModel.Create(["Oxygen", "Nitrogen"], new Composition(oxygen, 1 - oxygen), s_newer)
            .StateAt(Property.Temperature, temperature, Property.Pressure, 8e6);
        double expected = Fluid.LoadPure(name)
            .StateAt(Property.Temperature, temperature, Property.Pressure, 8e6).ThermalConductivity;

        Assert.ThrowsException<OutOfRangeException>(() => liquid.Viscosity);
        Close.AssertAreClose(expected, liquid.ThermalConductivity, tolerance);
    }

    /// <summary>The published method needs no correlation of the components, so it can do more than the estimate.</summary>
    [TestMethod]
    public void The_option_helps_where_a_component_has_no_correlation()
    {
        string[] names = ["R115", "R22"];

        Assert.ThrowsException<PropertyNotAvailableException>(
            () => StateOf(names, [0.5, 0.5], MixtureOptions.Default).Viscosity);
        Assert.IsTrue(StateOf(names, [0.5, 0.5]).Viscosity is > 1.5e-4 and < 3e-4);
    }

    /// <summary>Near its critical point the conductivity of a mixture rises too.</summary>
    [TestMethod]
    public void The_conductivity_is_enhanced_near_the_critical_point()
    {
        MixtureModel mixture = MultiFluidModel.Create(["CarbonDioxide", "Ethane"], new Composition(0.5, 0.5), s_newer);
        double temperature = mixture.Constant(Property.ReducingTemperature);
        double density = mixture.Constant(Property.ReducingMolarDensity);
        double At(double ofTemperature) => mixture.StateAt(
            Property.Temperature, ofTemperature * temperature, Property.MolarDensity, density, Phase.Gas).ThermalConductivity;

        Assert.IsTrue(At(1.02) > 1.2 * At(1.3));
    }

    [TestMethod]
    [DataRow("SRK")]
    [DataRow("PR")]
    [DataRow("PCSAFT")]
    public void Simple_equations_of_state_have_no_transport_properties(string model)
    {
        string names = model == "PCSAFT" ? "METHANE[0.4]&N-HEXANE[0.6]" : "Methane[0.4]&n-Hexane[0.6]";
        MixtureState state = ((MixtureModel)Fluid.Load($"{model}::{names}", s_configuration))
            .StateAt(Property.Temperature, 300, Property.MolarQuality, 0.4).Liquid!;

        foreach (Property property in s_transport)
        {
            Assert.ThrowsException<PropertyNotAvailableException>(() => state[property]);
        }
    }

    private static PureFluidState LiquidOf(PureFluidModel fluid, double temperature) =>
        fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);

    private static MultiFluidModel BlendOf(string[] names, double[] masses, MixtureOptions options) =>
        MultiFluidModel.Create(
            names,
            Composition.FromMasses(masses, [.. names.Select(name => Fluid.LoadPure(name).MolarMass)]),
            options);

    private static MixtureState StateOf(
        string[] names, double[] fractions, MixtureOptions? options = null, double pressure = 2e7) =>
        MultiFluidModel.Create(names, new Composition(fractions), options ?? s_newer)
            .StateAt(Property.Temperature, 300, Property.Pressure, pressure);

    private static MixtureModel Load(string name) => (MixtureModel)Fluid.Load(name, s_configuration);
}
