using CoolPropSharp.Mixtures.AmmoniaWater;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.AmmoniaWater;

/// <summary>Checks the lower limit of temperature for ammonia and water.</summary>
[TestClass]
public sealed class TripleLineTests
{
    [TestMethod]
    public void It_ends_at_the_triple_points_of_water_and_ammonia()
    {
        Assert.AreEqual(273.16, TripleLine.TemperatureAt(0));
        Assert.AreEqual(195.495, TripleLine.TemperatureAt(1));
    }

    /// <summary>A mistyped coefficient would tear the curve apart where two of its four parts meet.</summary>
    [TestMethod]
    [DataRow(0.33367)]
    [DataRow(0.58396)]
    [DataRow(0.81473)]
    public void Its_parts_meet(double ammonia) => Assert.AreEqual(
        TripleLine.TemperatureAt(ammonia), TripleLine.TemperatureAt(ammonia + 1e-9), 0.02);

    /// <summary>Two compounds of ammonia and water melt at the top of the two parts in the middle.</summary>
    [TestMethod]
    [DataRow(0.5, 193.549)]
    [DataRow(2.0 / 3, 194.380)]
    public void The_compounds_have_the_highest_temperature_nearby(double ammonia, double expected)
    {
        Assert.AreEqual(expected, TripleLine.TemperatureAt(ammonia), 1e-12);
        Assert.IsTrue(TripleLine.TemperatureAt(ammonia - 0.02) < expected);
        Assert.IsTrue(TripleLine.TemperatureAt(ammonia + 0.02) < expected);
    }
}
