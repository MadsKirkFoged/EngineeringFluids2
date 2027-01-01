using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>Checks the points of a <see cref="PhaseDiagram"/>.</summary>
[TestClass]
public sealed class PhaseDiagramTests
{
    private const double Atmosphere = 101_325;

    [TestMethod]
    [DataRow("Methane", "Ethane", Property.Pressure, 1e5)]
    [DataRow("Methane", "Ethane", Property.Temperature, 250.0)]
    [DataRow("Methane", "Ethane", Property.Pressure, 5e6)]
    [DataRow("Methane", "n-Decane", Property.Temperature, 350.0)]
    [DataRow("Ethanol", "Water", Property.Pressure, Atmosphere)]
    [DataRow("CarbonDioxide", "Ethane", Property.Temperature, 300.0)]
    [DataRow("Nitrogen", "Oxygen", Property.Pressure, Atmosphere)]
    [DataRow("Hydrogen", "Methane", Property.Temperature, 120.0)]
    [DataRow("R32", "R125", Property.Pressure, 1e6)]
    public void Every_point_is_an_equilibrium(string first, string second, Property property, double value)
    {
        MixtureModel mixture = MixtureOf(first, second);

        PhaseDiagram diagram = mixture.CalculatePhaseDiagram(property, value);

        Assert.IsTrue(diagram.IsComplete);
        foreach (PhaseDiagramPoint point in PointsWithTwoPhases(diagram))
        {
            Assert.AreEqual(value, property == Property.Temperature ? point.Temperature : point.Pressure, 1e-10 * value);
            MixtureState liquid = StateOf(mixture, point.Liquid, point.Temperature, point.LiquidMolarDensity);
            MixtureState vapour = StateOf(mixture, point.Vapour, point.Temperature, point.VapourMolarDensity);
            AssertHasPressure(point.Pressure, liquid);
            AssertHasPressure(point.Pressure, vapour);
            EquilibriumAssert.AreClose(liquid.FugacityOf(0), vapour.FugacityOf(0), 1e-9);
            EquilibriumAssert.AreClose(liquid.FugacityOf(1), vapour.FugacityOf(1), 1e-9);
        }
    }

    [TestMethod]
    [DataRow("Methane", "Ethane", Property.Pressure, 1e5)]
    [DataRow("Ethanol", "Water", Property.Pressure, Atmosphere)]
    [DataRow("Nitrogen", "Oxygen", Property.Temperature, 100.0)]
    [DataRow("CarbonDioxide", "Water", Property.Temperature, 298.15)]
    [DataRow("R32", "R125", Property.Pressure, 1e6)]
    public void No_third_phase_is_more_stable(string first, string second, Property property, double value)
    {
        MixtureModel mixture = MixtureOf(first, second);

        PhaseDiagram diagram = mixture.CalculatePhaseDiagram(property, value);

        foreach (PhaseDiagramPoint point in PointsWithTwoPhases(diagram))
        {
            EquilibriumAssert.IsStable(StateOf(mixture, point.Liquid, point.Temperature, point.LiquidMolarDensity));
        }
    }

    [TestMethod]
    [DataRow("Methane", "Ethane", Property.Pressure, 1e5)]
    [DataRow("Methane", "Ethane", Property.Temperature, 180.0)]
    [DataRow("Ethanol", "Water", Property.Temperature, 350.0)]
    [DataRow("Nitrogen", "Oxygen", Property.Pressure, Atmosphere)]
    [DataRow("CarbonDioxide", "n-Propane", Property.Pressure, 1e6)]
    [DataRow("R22", "R115", Property.Temperature, 273.15)]
    [DataRow("Benzene", "CycloHexane", Property.Pressure, Atmosphere)]
    public void The_points_are_those_of_the_states_with_a_vapour_quality(
        string first, string second, Property property, double value)
    {
        MixtureModel mixture = MixtureOf(first, second);
        Property other = property == Property.Temperature ? Property.Pressure : Property.Temperature;

        PhaseDiagram diagram = mixture.CalculatePhaseDiagram(property, value);

        foreach (double fraction in new[] { 0.02, 0.2, 0.37, 0.5, 0.71, 0.93 })
        {
            MixtureModel model = mixture.WithComposition(new Composition(fraction, 1 - fraction));
            double boiling = model.StateAt(property, value, Property.MolarQuality, 0)[other];
            double condensing = model.StateAt(property, value, Property.MolarQuality, 1)[other];
            EquilibriumAssert.AreClose(boiling, ValueOf(diagram.FindBubblePoints(fraction).Single()), 1e-9);
            EquilibriumAssert.AreClose(condensing, ValueOf(diagram.FindDewPoints(fraction).Single()), 1e-9);
        }

        double ValueOf(PhaseDiagramPoint point) => other == Property.Temperature ? point.Temperature : point.Pressure;
    }

    [TestMethod]
    [DataRow("Methane", "Ethane", Property.Pressure, 1e6)]
    [DataRow("R125", "R143a", Property.Temperature, 273.15)]
    [DataRow("Ethanol", "Water", Property.Pressure, Atmosphere)]
    [DataRow("Nitrogen", "Argon", Property.Temperature, 100.0)]
    public void The_ends_are_the_boiling_points_of_the_pure_fluids(string first, string second, Property property, double value)
    {
        // With the same gas constant, a mixture of only one component has exactly the equation of the pure fluid.
        MixtureModel mixture = Fluid.LoadMixture(
            [first, second], new Composition(0.5, 0.5), new MixtureOptions { UseUniversalGasConstant = false });

        PhaseDiagramCurve curve = mixture.CalculatePhaseDiagram(property, value).Curves.Single();

        AssertIsPure(second, curve.Points[0], 0);
        AssertIsPure(first, curve.Points[^1], 1);

        void AssertIsPure(string name, PhaseDiagramPoint end, double fraction)
        {
            PureFluidModel fluid = Fluid.LoadPure(name);
            FluidState liquid = fluid.StateAt(property, value, Property.MolarQuality, 0);
            FluidState vapour = fluid.StateAt(property, value, Property.MolarQuality, 1);
            Assert.AreEqual(fraction, end.Liquid[0]);
            Assert.AreEqual(fraction, end.Vapour[0]);
            EquilibriumAssert.AreClose(liquid.Temperature, end.Temperature, 1e-7);
            EquilibriumAssert.AreClose(liquid.Pressure, end.Pressure, 1e-7);
            EquilibriumAssert.AreClose(liquid.MolarDensity, end.LiquidMolarDensity, 1e-7);
            EquilibriumAssert.AreClose(vapour.MolarDensity, end.VapourMolarDensity, 1e-7);
        }
    }

    [TestMethod]
    [DataRow("Methane", "Ethane", Property.Temperature, 250.0)]
    [DataRow("Methane", "Ethane", Property.Pressure, 6e6)]
    [DataRow("CarbonDioxide", "Ethane", Property.Temperature, 300.0)]
    [DataRow("CarbonDioxide", "n-Propane", Property.Temperature, 320.0)]
    [DataRow("Hydrogen", "Methane", Property.Temperature, 120.0)]
    public void Where_a_component_is_supercritical_the_curve_ends_at_the_critical_point_of_the_mixture(
        string first, string second, Property property, double value)
    {
        MixtureModel mixture = MixtureOf(first, second);

        IReadOnlyList<PhaseDiagramPoint> points = mixture.CalculatePhaseDiagram(property, value).CriticalPoints;

        Assert.IsTrue(points.Count > 0);
        foreach (PhaseDiagramPoint point in points)
        {
            Assert.AreEqual(point.Liquid[0], point.Vapour[0]);
            Assert.AreEqual(point.LiquidMolarDensity, point.VapourMolarDensity);
            CriticalPoint critical = mixture.WithComposition(point.Liquid).FindCriticalPoints()
                .Where(candidate => candidate.IsStable)
                .MinBy(candidate => Math.Abs(candidate.Temperature - point.Temperature));
            EquilibriumAssert.AreClose(critical.Temperature, point.Temperature, 1e-6);
            EquilibriumAssert.AreClose(critical.Pressure, point.Pressure, 1e-5);
            EquilibriumAssert.AreClose(critical.MolarDensity, point.LiquidMolarDensity, 1e-4);
        }
    }

    [TestMethod]
    [DataRow("Methane", "Ethane", Property.Temperature, 180.0)]
    [DataRow("Ethanol", "Water", Property.Pressure, Atmosphere)]
    public void The_order_of_the_components_and_their_amounts_do_not_matter(
        string first, string second, Property property, double value)
    {
        PhaseDiagram diagram = MixtureOf(first, second).CalculatePhaseDiagram(property, value);

        PhaseDiagram mirrored =
            Fluid.LoadMixture([second, first], new Composition(0.1, 0.9)).CalculatePhaseDiagram(property, value);

        foreach (double fraction in new[] { 0.05, 0.4, 0.8 })
        {
            PhaseDiagramPoint expected = diagram.FindBubblePoints(fraction).Single();
            PhaseDiagramPoint actual = mirrored.FindBubblePoints(1 - fraction).Single();
            EquilibriumAssert.AreClose(expected.Temperature, actual.Temperature, 1e-10);
            EquilibriumAssert.AreClose(expected.Pressure, actual.Pressure, 1e-10);
            EquilibriumAssert.AreClose(expected.Vapour[0], actual.Vapour[1], 1e-9);
        }
    }

    private static MixtureModel MixtureOf(string first, string second) =>
        Fluid.LoadMixture([first, second], new Composition(0.5, 0.5));

    /// <summary>All points except pure components and critical points, where the phases cannot be compared.</summary>
    private static IEnumerable<PhaseDiagramPoint> PointsWithTwoPhases(PhaseDiagram diagram) => diagram.Curves
        .SelectMany(curve => curve.Points)
        .Where(point => point.Liquid[0] is > 0 and < 1 && point.LiquidMolarDensity != point.VapourMolarDensity);

    private static MixtureState StateOf(MixtureModel mixture, Composition composition, double temperature, double density) =>
        mixture.WithComposition(composition).StateAt(
            Property.Temperature, temperature, Property.MolarDensity, density, Phase.Gas);

    /// <summary>The pressure of a cold liquid is a small difference of large terms.</summary>
    private static void AssertHasPressure(double expected, MixtureState state) =>
        Assert.AreEqual(expected, state.Pressure, 1e-9 * expected + 1e-11 * state.MolarDensity * 8.314 * state.Temperature);
}
