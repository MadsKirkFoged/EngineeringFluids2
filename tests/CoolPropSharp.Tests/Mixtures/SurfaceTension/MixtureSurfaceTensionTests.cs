using CoolPropSharp.Data;
using CoolPropSharp.Mixtures.SurfaceTension;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.SurfaceTension;

/// <summary>
/// Checks the parachor model of A. Metallinou Log, V. Diky and M. L. Huber, Int. J. Thermophys. 44 (2023) 110. The article prints no
/// value to compare with, so blends are compared with their own published surface tension curves.
/// </summary>
[TestClass]
public sealed class MixtureSurfaceTensionTests
{
    private const double Exponent = 3.87;

    [TestMethod]
    public void All_154_published_pairs_are_there()
    {
        ParachorPairs pairs = ParachorPairs.Published;

        Assert.AreEqual(154, pairs.All.Count());
        Assert.AreEqual(Exponent, pairs.Exponent);

        // One from each of tables 3 to 8.
        AssertDelta(0.074, "Methane", "Ethane");
        AssertDelta(0.073, "Methanol", "n-Hexane");
        AssertDelta(0.433, "Water", "Acetone");
        AssertDelta(-0.062, "o-Xylene", "Acetone");
        AssertDelta(-0.050, "R152A", "n-Propane");
        AssertDelta(-0.678, "Hydrogen", "Argon");
        AssertDelta(0, "Water", "Neon");

        void AssertDelta(double expected, string first, string second)
        {
            string firstCas = FluidLibrary.Shipped.Find(first).Identity.CasNumber;
            string secondCas = FluidLibrary.Shipped.Find(second).Identity.CasNumber;
            Assert.AreEqual(expected, pairs.DeltaOf(firstCas, secondCas));
            Assert.AreEqual(expected, pairs.DeltaOf(secondCas, firstCas));
        }
    }

    /// <summary>The formulas are evaluated here as they are printed, with the properties of the pure fluids.</summary>
    [TestMethod]
    public void A_binary_mixture_follows_the_published_formulas()
    {
        // Methane is above 0.9 times its critical temperature here, ethane is below it.
        const double T = 180;
        MixtureState boiling = Boiling(Fluid.LoadMixture(["Methane", "Ethane"], new Composition(0.4, 0.6)), T, 0.3);
        double methane = ParachorOf("Methane", 0.9 * Fluid.LoadPure("Methane").Constant(Property.CriticalTemperature));
        double ethane = ParachorOf("Ethane", T);
        double mixed = (1 - 0.074) * (methane + ethane) / 2;

        double expected = Math.Pow(ContributionOf(boiling.Liquid!) - ContributionOf(boiling.Vapour!), Exponent);

        AssertRelative(expected, boiling[Property.SurfaceTension], 1e-9);

        double ContributionOf(MixtureState phase)
        {
            (double x, double y) = (phase.Model.Composition[0], phase.Model.Composition[1]);
            return (x * x * methane + y * y * ethane + 2 * x * y * mixed) * phase.MolarDensity;
        }

        static double ParachorOf(string name, double temperature)
        {
            PureFluidModel fluid = Fluid.LoadPure(name);
            PureFluidState liquid = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);
            PureFluidState vapour = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1);
            return Math.Pow(liquid[Property.SurfaceTension], 1 / Exponent) / (liquid.MolarDensity - vapour.MolarDensity);
        }
    }

    [TestMethod]
    [DataRow("Methane", "Ethane", 150)]
    [DataRow("R32", "R125", 280)]
    [DataRow("Water", "Methane", 400)]
    public void Without_other_components_it_is_that_of_the_pure_fluid(string name, string absent, double temperature)
    {
        double expected = Fluid.LoadPure(name)
            .StateAt(Property.Temperature, temperature, Property.MolarQuality, 0.5)[Property.SurfaceTension];
        MixtureModel mixture = Fluid.LoadMixture([name, absent], new Composition(1, 0));

        // The mixture has the universal gas constant, so its densities differ a little from those of the pure fluid.
        AssertRelative(expected, Boiling(mixture, temperature, 0.5)[Property.SurfaceTension], 2e-5);
    }

    /// <summary>
    /// The curves of the blends were fitted to measurements (Okada-IJT-1999 in their data files). Closer to the critical point the
    /// relative difference grows, because the surface tension goes to zero.
    /// </summary>
    [TestMethod]
    [DataRow("R410A", 0.65, 0.01)]
    [DataRow("R410A", 0.75, 0.01)]
    [DataRow("R410A", 0.85, 0.01)]
    [DataRow("R404A", 0.65, 0.015)]
    [DataRow("R404A", 0.75, 0.015)]
    [DataRow("R404A", 0.85, 0.015)]
    [DataRow("R507A", 0.65, 0.015)]
    [DataRow("R507A", 0.75, 0.015)]
    [DataRow("R507A", 0.85, 0.015)]
    [DataRow("R407C", 0.65, 0.03)]
    [DataRow("R407C", 0.75, 0.03)]
    [DataRow("R407C", 0.85, 0.03)]
    public void Refrigerant_blends_agree_with_their_own_curves(string name, double reducedTemperature, double tolerance)
    {
        PureFluidModel blend = Fluid.LoadPure(name);
        double temperature = reducedTemperature * blend.Constant(Property.CriticalTemperature);
        double expected = blend.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0)[Property.SurfaceTension];

        double ofMixture = Boiling(Fluid.Load(name + ".mix"), temperature, 0)[Property.SurfaceTension];

        AssertRelative(expected, ofMixture, tolerance);
    }

    [TestMethod]
    public void The_order_of_the_components_does_not_matter()
    {
        MixtureModel forward = Fluid.LoadMixture(["R32", "R125", "R134a"], new Composition(0.2, 0.3, 0.5));
        MixtureModel backward = Fluid.LoadMixture(["R134a", "R125", "R32"], new Composition(0.5, 0.3, 0.2));

        AssertRelative(
            Boiling(forward, 280, 0.4)[Property.SurfaceTension], Boiling(backward, 280, 0.4)[Property.SurfaceTension], 1e-9);
    }

    [TestMethod]
    public void It_vanishes_at_the_critical_point()
    {
        FluidModel mixture = Fluid.Load("R410A.mix");
        double critical = mixture.Constant(Property.CriticalTemperature);

        double[] values = [.. new[] { 10.0, 1.0, 0.1 }
            .Select(distance => Boiling(mixture, critical - distance, 0)[Property.SurfaceTension])];

        CollectionAssert.AreEqual(values.OrderDescending().ToArray(), values);
        Assert.IsTrue(values[^1] is >= 0 and < 1e-6, $"{values[^1]} N/m");
    }

    [TestMethod]
    public void Bubble_point_dew_point_and_the_states_between_have_a_value()
    {
        FluidModel mixture = Fluid.Load("R407C.mix");

        double[] values = [.. new[] { 0, 0.25, 0.5, 0.75, 1 }
            .Select(quality => Boiling(mixture, 280, quality)[Property.SurfaceTension])];

        // The liquid that remains contains more and more R134a, which has the highest surface tension.
        CollectionAssert.AreEqual(values.Order().ToArray(), values);
    }

    [TestMethod]
    [DataRow(GergEdition.Gerg2004)]
    [DataRow(GergEdition.Gerg2008)]
    public void A_natural_gas_of_GERG_has_nearly_the_same_value(GergEdition edition)
    {
        string[] names = ["Methane", "Ethane", "Propane", "Nitrogen"];
        var composition = new Composition(0.8, 0.1, 0.05, 0.05);

        double ofGerg = Boiling(GergModel.Create(edition, names, composition), 160, 0)[Property.SurfaceTension];

        AssertRelative(Boiling(Fluid.LoadMixture(names, composition), 160, 0)[Property.SurfaceTension], ofGerg, 0.01);
    }

    [TestMethod]
    public void A_component_far_below_its_triple_point_does_not_prevent_it()
    {
        MixtureModel gas = Fluid.LoadMixture(["Methane", "CarbonDioxide"], new Composition(0.98, 0.02));
        double ofMethane = Fluid.LoadPure("Methane")
            .StateAt(Property.Temperature, 170, Property.MolarQuality, 0)[Property.SurfaceTension];

        AssertRelative(ofMethane, Boiling(gas, 170, 0)[Property.SurfaceTension], 0.1);
    }

    [TestMethod]
    public void A_mixture_with_water_is_refused()
    {
        AssertRefusal(Boiling(Fluid.LoadMixture(["Ethanol", "Water"], new Composition(0.5, 0.5)), 350, 0.5), "with Water");
        AssertRefusal(
            Boiling(MultiFluidModel.Create(["Ammonia", "Water"], new Composition(0.5, 0.5)), 350, 0.5), "with Water");
        AssertRefusal(Boiling(Fluid.Load("Ammonia[0.5]&Water[0.5]"), 350, 0.5), "no equation for the surface tension");
    }

    /// <summary>The lighter phase is almost pure nitrogen at 63 MPa, with a density of 22 mol/dm³.</summary>
    [TestMethod]
    public void Two_liquids_are_refused()
    {
        MixtureState state = Boiling(Fluid.LoadMixture(["Ammonia", "Nitrogen"], new Composition(0.5, 0.5)), 199, 0.5);

        AssertRefusal(state, "two liquids");
    }

    [TestMethod]
    public void A_component_without_a_curve_is_named()
    {
        MixtureModel mixture = Fluid.LoadMixture(["R1132(E)", "R1234yf"], new Composition(0.5, 0.5));

        AssertRefusal(Boiling(mixture, 280, 0), "R1132(E)");
    }

    [TestMethod]
    public void A_single_phase_and_the_separated_phases_have_none()
    {
        FluidModel mixture = Fluid.Load("R410A.mix");
        AssertRefusal(
            (MixtureState)mixture.StateAt(Property.Temperature, 300, Property.Pressure, 1e5), "between liquid and vapour");
        AssertRefusal(Boiling(mixture, 280, 0.5).Liquid!, "between liquid and vapour");
    }

    private static MixtureState Boiling(FluidModel mixture, double temperature, double quality) =>
        (MixtureState)mixture.StateAt(Property.Temperature, temperature, Property.MolarQuality, quality);

    private static void AssertRefusal(MixtureState state, string reason) => StringAssert.Contains(
        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.SurfaceTension]).Message, reason);

    private static void AssertRelative(double expected, double actual, double tolerance) =>
        Assert.AreEqual(expected, actual, tolerance * Math.Abs(expected));
}
