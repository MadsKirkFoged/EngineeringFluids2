using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Transport;

/// <summary>Tests the surface tensions that this library adds to those of CoolProp.</summary>
[TestClass]
public class AddedSurfaceTensionTests
{
    /// <summary>M. L. Huber, NISTIR 8209 (2018), table 10. Values in N/m.</summary>
    [TestMethod]
    [DataRow("VinylChloride", 382.5, 0.0044838)]
    [DataRow("Dichloroethane", 505.4, 0.0050403)]
    [DataRow("HFE143m", 340.1, 0.0038511)]
    [DataRow("n-Perfluorohexane", 403.2, 0.0025401)]
    [DataRow("Chlorine", 375.2, 0.0041019)]
    [DataRow("3-Methylpentane", 455.4, 0.0030857)]
    [DataRow("22Dimethylbutane", 441, 0.0028459)]
    [DataRow("23Dimethylbutane", 450.5, 0.0029538)]
    [DataRow("n-Docosane", 713, 0.0027968)]
    [DataRow("Monoethanolamine", 604.3, 0.0122595)]
    [DataRow("Diethanolamine", 662.8, 0.0059581)]
    public void The_surface_tension_is_that_of_the_report(string fluid, double temperature, double expected) =>
        AssertAreClose(expected, SurfaceTensionOf(fluid, temperature), 1e-4);

    /// <summary>
    /// S. Iwasaki, C. Kondou and Y. Higashi (2020) print the parachor of each fluid, which follows from the surface tension and
    /// the densities of liquid and vapour. They calculated it from their measurements, not from the equation.
    /// </summary>
    [TestMethod]
    [DataRow("R1123", 121)]
    [DataRow("R1243zf", 168)]
    [DataRow("R1233zd(E)", 202)]
    [DataRow("R1224YDZ", 207)]
    [DataRow("R1336mzz(Z)", 232)]
    [DataRow("R1336mzz(E)", 221)]
    public void Surface_tension_and_densities_give_the_published_parachor(string name, double expected)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double temperature = 0.8 * fluid.Constant(Property.CriticalTemperature);
        double liquid = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0).MolarDensity;
        double vapour = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1).MolarDensity;

        // The usual units are mN/m and mol/cm³.
        double parachor = Math.Pow(SurfaceTensionOf(name, temperature) * 1e3, 0.25) / ((liquid - vapour) * 1e-6);

        AssertAreClose(expected, parachor, 0.02);
    }

    [TestMethod]
    [DataRow("VinylChloride")]
    [DataRow("Dichloroethane")]
    [DataRow("HFE143m")]
    [DataRow("n-Perfluorohexane")]
    [DataRow("Chlorine")]
    [DataRow("MethylLinolenate")]
    [DataRow("R1123")]
    [DataRow("R1243zf")]
    [DataRow("R1233zd(E)")]
    [DataRow("R1224YDZ")]
    [DataRow("R1336mzz(Z)")]
    [DataRow("R1336mzz(E)")]
    public void The_surface_tension_falls_to_zero_at_the_critical_point(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double critical = fluid.Constant(Property.CriticalTemperature);
        double lowest = Math.Max(fluid.Constant(Property.TriplePointTemperature), 0.4 * critical);

        double[] values = [.. Enumerable.Range(0, 51).Select(
            i => SurfaceTensionOf(name, lowest + (0.995 * critical - lowest) * i / 50))];

        Assert.IsTrue(values.Zip(values.Skip(1)).All(pair => pair.First > pair.Second));
        Assert.IsTrue(values[^1] > 0 && values[^1] < 0.02 * values[0], $"{values[^1]} N/m");
    }

    private static double SurfaceTensionOf(string fluid, double temperature) => Fluid.LoadPure(fluid).StateAt(
        Property.Temperature, temperature, Property.MolarQuality, 0)[Property.SurfaceTension];
}
