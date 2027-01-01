using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Documentation;

/// <summary>Examples of the chapters about mixtures and about the refrigeration cycle.</summary>
[TestClass]
public class MixtureExamples
{
    [TestMethod]
    public void MixtureOfTwoPhases()
    {
        #region MixtureOfTwoPhases
        // Mole fractions, in the order of the names. They must add up to 1.
        MixtureModel gas = Fluid.LoadMixture(["Methane", "Ethane"], new Composition(0.8, 0.2));
        MixtureState state = gas.StateAt(Property.Pressure, 2e6, Property.Temperature, 200);

        double quality = state.VapourQuality!.Value; // 0.8354 mol/mol

        // Liquid and vapour are states of their own, each with its own composition.
        double methaneInLiquid = state.Liquid!.Model.Composition[0]; // 0.3662 mol/mol
        double methaneInVapour = state.Vapour!.Model.Composition[0]; // 0.8855 mol/mol
        double densityOfLiquid = state.Liquid.MassDensity; // 453.61 kg/m3

        // The same mixture as text:
        double same = CoolProp.PropsSI("Q", "P", 2e6, "T", 200, "Methane[0.8]&Ethane[0.2]"); // 0.8354
        #endregion

        DocumentedExample.Check([quality, methaneInLiquid, methaneInVapour, densityOfLiquid, same]);
    }

    [TestMethod]
    public void CompositionFromMasses()
    {
        #region CompositionFromMasses
        string[] names = ["R32", "R1234yf"];
        double[] molarMasses = [.. names.Select(name => Fluid.Load(name).MolarMass)];

        // R454B has 68.9 % of R32 by mass.
        MixtureModel blend = Fluid.LoadMixture(names, Composition.FromMasses([68.9, 31.1], molarMasses));
        double moleFraction = blend.Composition[0]; // 0.8292 mol/mol

        // Another composition is another model.
        MixtureModel leaner = blend.WithComposition(new Composition(0.8, 0.2));
        #endregion

        Assert.AreEqual(0.8, leaner.Composition[0]);
        DocumentedExample.Check([moleFraction]);
    }

    [TestMethod]
    public void RefrigerantBlend()
    {
        #region RefrigerantBlend
        FluidModel blend = Fluid.Load("R454C.mix");

        double bubblePoint = blend.StateAt(Property.Pressure, 5e5, Property.MolarQuality, 0).Temperature; // 268.60 K
        double dewPoint = blend.StateAt(Property.Pressure, 5e5, Property.MolarQuality, 1).Temperature; // 276.86 K
        double glide = dewPoint - bubblePoint; // 8.26 K

        // The type MixtureModel has more to offer, such as the composition of the liquid.
        MixtureModel mixture = (MixtureModel)blend;
        MixtureState boiling = mixture.StateAt(Property.Pressure, 5e5, Property.MolarQuality, 0.5);
        double fractionOfR32 = boiling.Liquid!.Model.Composition[0]; // 0.2532 mol/mol

        IReadOnlyList<string> allBlends = Fluid.PredefinedMixtureNames;
        #endregion

        Assert.IsTrue(allBlends.Contains("R454C.mix"));
        DocumentedExample.Check([bubblePoint, dewPoint, glide, fractionOfR32]);
    }

    [TestMethod]
    public void Envelope()
    {
        #region Envelope
        MixtureModel gas = Fluid.LoadMixture(["Methane", "Propane"], new Composition(0.9, 0.1));
        PhaseEnvelope envelope = gas.CalculatePhaseEnvelope();

        // Above this temperature nothing condenses, whatever the pressure is.
        double highestTemperature = envelope.Cricondentherm.Temperature; // 255.78 K
        double highestPressure = envelope.Cricondenbar.Pressure; // 8.427e6 Pa

        // The points of the curve, for a drawing:
        IEnumerable<(double, double)> curve = envelope.Points.Select(point => (point.Temperature, point.Pressure));

        CriticalPoint critical = gas.FindCriticalPoints().First(point => point.IsStable);
        double criticalTemperature = critical.Temperature; // 225.89 K
        #endregion

        DocumentedExample.Check([highestTemperature, highestPressure, criticalTemperature]);
    }

    [TestMethod]
    public void DiagramOfTwoComponents()
    {
        #region DiagramOfTwoComponents
        // The composition of the model has no influence on the diagram.
        MixtureModel mixture = Fluid.LoadMixture(["Ethanol", "Water"], new Composition(0.5, 0.5));
        PhaseDiagram diagram = mixture.CalculatePhaseDiagram(Property.Pressure, 101_325);

        // Each point has the boiling liquid and the vapour above it: here both curves for a drawing.
        PhaseDiagramPoint[] points = [.. diagram.Curves.SelectMany(curve => curve.Points)];
        IEnumerable<(double, double)> bubbleCurve = points.Select(point => (point.Liquid[0], point.Temperature));
        IEnumerable<(double, double)> dewCurve = points.Select(point => (point.Vapour[0], point.Temperature));

        PhaseDiagramPoint azeotrope = diagram.Azeotropes[0];
        double temperature = azeotrope.Temperature; // 351.44 K
        double ethanol = azeotrope.Liquid[0]; // 0.8918 mol/mol
        #endregion

        DocumentedExample.Check([temperature, ethanol]);
        Assert.AreEqual(78.2, temperature - 273.15, 0.2, "handbooks: 78.2 °C and about 0.89 mol/mol of ethanol");
        Assert.AreEqual(0.89, ethanol, 0.01);
    }

    [TestMethod]
    public void PairWithoutParameters()
    {
        #region PairWithoutParameters
        string[] names = ["Propylene", "R1234yf"];
        var half = new Composition(0.5, 0.5);

        // Nobody has published parameters for this pair, so Fluid.LoadMixture(names, half) throws an exception.
        // An estimate must be asked for:
        var options = new MixtureOptions { EstimateForUnknownPairs = InteractionEstimate.LemmonMcLinden };
        MultiFluidModel mixture = MultiFluidModel.Create(names, half, options);
        int estimatedPairs = mixture.EstimatedPairs.Count; // 1
        double boiling = mixture.StateAt(Property.Pressure, 5e5, Property.MolarQuality, 0).Temperature; // 272.68 K
        #endregion

        Assert.ThrowsException<UnknownFluidException>(() => Fluid.LoadMixture(names, half));
        DocumentedExample.Check([estimatedPairs, boiling]);
    }

    [TestMethod]
    public void RefrigerationCycle()
    {
        #region RefrigerationCycle
        // Heat pump with propane, one stage, no pressure losses. 1: inlet of the compressor, 2: its outlet,
        // 3: outlet of the condenser, 4: inlet of the evaporator.
        const double ZeroCelsius = 273.15;
        const double Evaporation = ZeroCelsius - 10;
        const double Condensation = ZeroCelsius + 40;
        const double Superheating = 5;
        const double Subcooling = 5;
        const double IsentropicEfficiency = 0.7;
        const double HeatingCapacity = 10_000;

        FluidModel fluid = Fluid.Load("Propane");
        double lowPressure = fluid.StateAt(Property.Temperature, Evaporation, Property.MolarQuality, 1).Pressure; // 345280 Pa
        double highPressure = fluid.StateAt(Property.Temperature, Condensation, Property.MolarQuality, 1).Pressure; // 1369420 Pa

        FluidState state1 = fluid.StateAt(
            Property.Pressure, lowPressure, Property.Temperature, Evaporation + Superheating);

        // The real compressor needs more work than the one with constant entropy.
        FluidState ideal = fluid.StateAt(Property.Pressure, highPressure, Property.MassEntropy, state1.MassEntropy);
        double work = (ideal.MassEnthalpy - state1.MassEnthalpy) / IsentropicEfficiency; // 94904 J/kg
        FluidState state2 = fluid.StateAt(
            Property.Pressure, highPressure, Property.MassEnthalpy, state1.MassEnthalpy + work);
        double dischargeTemperature = state2.Temperature - ZeroCelsius; // 64.08 °C

        // The liquid is colder than the bubble point, which is the condensation temperature of a pure fluid.
        double bubblePoint = fluid.StateAt(Property.Pressure, highPressure, Property.MolarQuality, 0).Temperature;
        FluidState state3 = fluid.StateAt(
            Property.Pressure, highPressure, Property.Temperature, bubblePoint - Subcooling);

        // The expansion valve keeps the enthalpy.
        FluidState state4 = fluid.StateAt(Property.Pressure, lowPressure, Property.MassEnthalpy, state3.MassEnthalpy);
        double qualityAfterValve = state4.VapourQuality!.Value; // 0.3024

        double heat = state2.MassEnthalpy - state3.MassEnthalpy; // 374065 J/kg
        double coefficientOfPerformance = heat / work; // 3.942
        double massFlow = HeatingCapacity / heat; // 0.02673 kg/s
        double volumePerHour = massFlow / state1.MassDensity * 3600; // 12.93 m3/h
        #endregion

        DocumentedExample.Check(
        [
            lowPressure, highPressure, work, dischargeTemperature, qualityAfterValve, heat, coefficientOfPerformance,
            massFlow, volumePerHour,
        ]);
        Assert.AreEqual(heat, work + state1.MassEnthalpy - state4.MassEnthalpy, 1e-6, "energy balance of the cycle");
        Assert.IsTrue(coefficientOfPerformance < Condensation / (Condensation - Evaporation), "Carnot");
    }
}
