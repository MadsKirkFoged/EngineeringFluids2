using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>Checks azeotropes, ranges with three phases, gaps and refusals of a <see cref="PhaseDiagram"/>.</summary>
[TestClass]
public sealed class PhaseDiagramShapeTests
{
    private const double Atmosphere = 101_325;

    [TestMethod]
    [DataRow("R125", "R143a", Property.Pressure, Atmosphere)]
    [DataRow("R125", "R143a", Property.Temperature, 273.15)]
    [DataRow("R22", "R115", Property.Temperature, 273.15)]
    [DataRow("Ethanol", "Water", Property.Pressure, Atmosphere)]
    [DataRow("Ethanol", "Water", Property.Temperature, 350.0)]
    [DataRow("CarbonDioxide", "Ethane", Property.Temperature, 270.0)]
    [DataRow("R134a", "R1234yf", Property.Temperature, 300.0)]
    [DataRow("Benzene", "CycloHexane", Property.Pressure, Atmosphere)]
    public void At_an_azeotrope_both_curves_touch_and_have_an_extreme(
        string first, string second, Property property, double value)
    {
        PhaseDiagram diagram = MixtureOf(first, second).CalculatePhaseDiagram(property, value);

        PhaseDiagramPoint azeotrope = diagram.Azeotropes.Single();

        Assert.AreEqual(azeotrope.Liquid[0], azeotrope.Vapour[0], 1e-9);
        Assert.IsTrue(azeotrope.LiquidMolarDensity > 2 * azeotrope.VapourMolarDensity);
        CollectionAssert.Contains(diagram.Curves.Single().Points.ToList(), azeotrope);

        // All other points are above it, or all are below it.
        double[] differences =
        [
            .. diagram.Curves.Single().Points.Where(point => point != azeotrope).Select(point => property == Property.Pressure
                ? point.Temperature - azeotrope.Temperature
                : point.Pressure - azeotrope.Pressure),
        ];
        Assert.IsTrue(differences.All(difference => difference > 0) || differences.All(difference => difference < 0));
    }

    [TestMethod]
    public void The_azeotrope_of_ethanol_and_water_is_where_every_textbook_has_it()
    {
        PhaseDiagramPoint azeotrope =
            MixtureOf("Ethanol", "Water").CalculatePhaseDiagram(Property.Pressure, Atmosphere).Azeotropes.Single();

        // About 95.6 % of the mass and 78.2 °C.
        double massOfEthanol = azeotrope.Liquid[0] * 46.07;
        Assert.AreEqual(0.956, massOfEthanol / (massOfEthanol + azeotrope.Liquid[1] * 18.015), 0.003);
        Assert.AreEqual(351.3, azeotrope.Temperature, 0.2);
    }

    [TestMethod]
    [DataRow("R507A", "R125", "R143a", 0.01)]
    [DataRow("R502", "R22", "R115", 0.5)]
    public void A_refrigerant_sold_as_an_azeotrope_boils_almost_like_a_pure_fluid(
        string name, string first, string second, double difference)
    {
        // The equations put the azeotrope of R22 and R115 at a composition that is a little different from R502.
        var blend = (MixtureModel)Fluid.Load(name + ".mix");
        CollectionAssert.AreEquivalent(new[] { first, second }, blend.Components.ToArray());
        double fraction = blend.Composition[0];

        PhaseDiagram diagram = blend.CalculatePhaseDiagram(Property.Pressure, Atmosphere);

        Assert.AreEqual(1, diagram.Azeotropes.Count);
        double boiling = diagram.FindBubblePoints(fraction).Single().Temperature;
        double condensing = diagram.FindDewPoints(fraction).Single().Temperature;
        Assert.AreEqual(boiling, condensing, difference);
    }

    [TestMethod]
    public void Three_curves_meet_where_a_second_liquid_appears()
    {
        PhaseDiagram diagram =
            MixtureOf("CarbonDioxide", "Water").CalculatePhaseDiagram(Property.Temperature, 298.15);

        Assert.IsFalse(diagram.IsComplete);
        PhaseDiagramPoint[] corners =
        [
            .. diagram.Curves.Where(curve => curve.Start == PhaseDiagramEnd.ThirdPhase).Select(curve => curve.Points[0]),
            .. diagram.Curves.Where(curve => curve.End == PhaseDiagramEnd.ThirdPhase).Select(curve => curve.Points[^1]),
        ];
        Assert.AreEqual(3, corners.Length);
        foreach (PhaseDiagramPoint corner in corners)
        {
            EquilibriumAssert.AreClose(corners[0].Pressure, corner.Pressure, 1e-6);
        }

        // Each of the three phases belongs to two of the curves.
        double[] fractions = [.. corners.SelectMany(corner => new[] { corner.Liquid[0], corner.Vapour[0] }).Order()];
        for (int i = 0; i < fractions.Length; i += 2)
        {
            EquilibriumAssert.AreClose(fractions[i], fractions[i + 1], 1e-6);
        }
    }

    [TestMethod]
    public void Above_an_azeotrope_that_became_critical_there_are_two_separate_regions()
    {
        PhaseDiagram diagram = MixtureOf("CarbonDioxide", "Ethane").CalculatePhaseDiagram(Property.Temperature, 300);

        Assert.AreEqual(2, diagram.Curves.Count);
        Assert.AreEqual(2, diagram.CriticalPoints.Count);
        Assert.AreEqual(0, diagram.FindBubblePoints(0.5).Count);
        Assert.AreEqual(0, diagram.FindDewPoints(0.5).Count);
    }

    [TestMethod]
    public void Above_both_critical_pressures_the_region_lies_between_two_critical_points()
    {
        PhaseDiagramCurve curve =
            MixtureOf("Methane", "Ethane").CalculatePhaseDiagram(Property.Pressure, 6e6).Curves.Single();

        Assert.AreEqual(PhaseDiagramEnd.CriticalPoint, curve.Start);
        Assert.AreEqual(PhaseDiagramEnd.CriticalPoint, curve.End);
    }

    [TestMethod]
    public void The_points_at_a_given_pressure_are_calculated_exactly()
    {
        MixtureModel mixture = MixtureOf("CarbonDioxide", "Ethane");
        PhaseDiagram diagram = mixture.CalculatePhaseDiagram(Property.Temperature, 270);

        IReadOnlyList<PhaseDiagramPoint> points = diagram.FindPoints(Property.Pressure, 3.5e6);

        // The pressure rises to the azeotrope and falls again.
        Assert.AreEqual(2, points.Count);
        foreach (PhaseDiagramPoint point in points)
        {
            EquilibriumAssert.AreClose(3.5e6, point.Pressure, 1e-10);
            MixtureState boiling = mixture.WithComposition(point.Liquid)
                .StateAt(Property.Temperature, 270, Property.MolarQuality, 0);
            EquilibriumAssert.AreClose(boiling.Pressure, point.Pressure, 1e-9);
        }

        Assert.AreEqual(0, diagram.FindPoints(Property.Pressure, 5e6).Count);
    }

    [TestMethod]
    [DataRow("SRK::Methane&Propane")]
    [DataRow("PR::Methane&Propane")]
    [DataRow("GERG2008::Methane&Propane")]
    [DataRow("Ammonia&Water")]
    public void Every_kind_of_mixture_has_a_diagram(string name)
    {
        var mixture = (MixtureModel)Fluid.Load(name.Replace("&", "[0.5]&", StringComparison.Ordinal) + "[0.5]");

        PhaseDiagram diagram = mixture.CalculatePhaseDiagram(Property.Pressure, 1e6);

        Assert.IsTrue(diagram.IsComplete);
        foreach (double fraction in new[] { 0.1, 0.5, 0.9 })
        {
            MixtureModel model = mixture.WithComposition(new Composition(fraction, 1 - fraction));
            EquilibriumAssert.AreClose(
                model.StateAt(Property.Pressure, 1e6, Property.MolarQuality, 0).Temperature,
                diagram.FindBubblePoints(fraction).Single().Temperature,
                1e-9);
        }
    }

    [TestMethod]
    public void A_curve_that_leaves_the_range_of_the_equations_ends_there()
    {
        MixtureModel mixture = GergModel.Create(GergEdition.Gerg2008, ["methane", "hydrogen"], new Composition(0.5, 0.5));

        PhaseDiagram diagram = mixture.CalculatePhaseDiagram(Property.Pressure, 1e6);

        Assert.IsFalse(diagram.IsComplete);
        PhaseDiagramCurve curve = diagram.Curves.Single();
        Assert.AreEqual(PhaseDiagramEnd.LimitOfEquations, curve.Start);
        Assert.AreEqual(PhaseDiagramEnd.PureComponent, curve.End);
        Assert.IsTrue(curve.Points.All(point => point.Temperature >= 60));
        Assert.ThrowsException<OutOfRangeException>(() => mixture.CalculatePhaseDiagram(Property.Temperature, 50));
    }

    [TestMethod]
    public void A_mixture_without_checks_of_the_limits_has_a_diagram_beyond_them()
    {
        MixtureModel mixture = GergModel.Create(
            GergEdition.Gerg2008,
            ["methane", "hydrogen"],
            new Composition(0.5, 0.5),
            new MixtureOptions { CheckLimits = false });

        PhaseDiagram diagram = mixture.CalculatePhaseDiagram(Property.Temperature, 55);

        PhaseDiagramPoint point = diagram.FindBubblePoints(0.99).Single();
        double expected = mixture.WithComposition(new Composition(0.99, 0.01))
            .StateAt(Property.Temperature, 55, Property.MolarQuality, 0).Pressure;
        EquilibriumAssert.AreClose(expected, point.Pressure, 1e-9);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("Ethane", 1e-4)]
    [DataRow("Ethane", 1e-5)]
    [DataRow("Methane", 1e-5)]
    [DataRow("Methane", 1e-7)]
    [DataRow("Methane", 0.0)]
    public void Next_to_the_critical_temperature_of_a_component_the_diagram_ends_close_to_its_critical_point(
        string component, double distance)
    {
        PureFluidModel fluid = Fluid.LoadPure(component);
        double temperature = fluid.Constant(Property.CriticalTemperature) * (1 - distance);

        PhaseDiagram diagram = MixtureOf("Methane", "Ethane").CalculatePhaseDiagram(Property.Temperature, temperature);

        PhaseDiagramCurve curve = component == "Methane" ? diagram.Curves[^1] : diagram.Curves[0];
        PhaseDiagramPoint end = component == "Methane" ? curve.Points[^1] : curve.Points[0];
        Assert.AreEqual(component == "Methane" ? 1 : 0, end.Liquid[0], 1e-3);
        EquilibriumAssert.AreClose(fluid.Constant(Property.CriticalPressure), end.Pressure, 1e-2);
    }

    [TestMethod]
    [DataRow("PR::HeavyWater[0.5]&MM[0.5]", 1923803.0)]
    [DataRow("SRK::Neon[0.5]&R40[0.5]", 275660.0)]
    public void No_point_occurs_twice(string name, double pressure)
    {
        PhaseDiagram diagram = ((MixtureModel)Fluid.Load(name)).CalculatePhaseDiagram(Property.Pressure, pressure);

        foreach (PhaseDiagramCurve curve in diagram.Curves)
        {
            Assert.AreEqual(curve.Points.Count, curve.Points.Distinct().Count());
        }
    }

    [TestMethod]
    public void What_is_not_possible_is_refused()
    {
        MixtureModel mixture = MixtureOf("Methane", "Ethane");
        MixtureModel three = SampleMixtures.LightGas;
        PhaseDiagram diagram = mixture.CalculatePhaseDiagram(Property.Pressure, 1e6);

        Assert.ThrowsException<PropertyNotAvailableException>(() => three.CalculatePhaseDiagram(Property.Pressure, 1e6));
        Assert.ThrowsException<ArgumentException>(() => mixture.CalculatePhaseDiagram(Property.MassDensity, 1));
        Assert.ThrowsException<OutOfRangeException>(() => mixture.CalculatePhaseDiagram(Property.Pressure, -1));
        Assert.ThrowsException<OutOfRangeException>(() => mixture.CalculatePhaseDiagram(Property.Temperature, double.NaN));
        Assert.ThrowsException<SolutionNotFoundException>(() => mixture.CalculatePhaseDiagram(Property.Pressure, 9e6));
        Assert.ThrowsException<SolutionNotFoundException>(() => mixture.CalculatePhaseDiagram(Property.Pressure, 1e-30));
        Assert.ThrowsException<ArgumentException>(() => diagram.FindPoints(Property.Pressure, 1e6));
        Assert.ThrowsException<ArgumentException>(() => diagram.FindPoints(Property.MassDensity, 1));
    }

    [TestMethod]
    public void A_model_without_a_phase_envelope_has_no_diagram_either()
    {
        var composition = new Composition(0.5, 0.5);
        MixtureModel[] models =
        [
            PcSaftModel.Create(["METHANE", "N-HEXANE"], composition),
            Aga8DetailModel.Create(["Methane", "Nitrogen"], composition),
        ];

        foreach (MixtureModel model in models)
        {
            Assert.ThrowsException<PropertyNotAvailableException>(() => model.CalculatePhaseEnvelope());
            Assert.ThrowsException<PropertyNotAvailableException>(() => model.CalculatePhaseDiagram(Property.Pressure, 1e6));
        }
    }

    private static MixtureModel MixtureOf(string first, string second) =>
        Fluid.LoadMixture([first, second], new Composition(0.5, 0.5));
}
