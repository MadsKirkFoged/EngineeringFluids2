using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>Tests the limits up to which vapour can be compressed and liquid be stretched.</summary>
[TestClass]
public sealed class SpinodalTests
{
    private const Property T = Property.Temperature;
    private const Property Q = Property.MolarQuality;

    [TestMethod]
    [DataRow("Water", 300.0)]
    [DataRow("Water", 600.0)]
    [DataRow("CarbonDioxide", 217.0)]
    [DataRow("CarbonDioxide", 303.0)]
    [DataRow("R134a", 280.0)]
    [DataRow("n-Propane", 150.0)]
    [DataRow("Ammonia", 400.0)]
    [DataRow("R410A", 300.0)]
    [DataRow("Helium", 4.0)]
    public void The_pressure_does_not_change_with_density_at_both_limits(string name, double temperature)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        PureFluidState vapour = fluid.StateAt(T, temperature, Q, 1);
        PureFluidState liquid = fluid.StateAt(T, temperature, Q, 0);

        (SpinodalPoint ofVapour, SpinodalPoint ofLiquid) = fluid.SpinodalAt(temperature);

        Assert.IsTrue(vapour.MolarDensity < ofVapour.MolarDensity);
        Assert.IsTrue(ofVapour.MolarDensity < ofLiquid.MolarDensity);
        Assert.IsTrue(ofLiquid.MolarDensity < liquid.MolarDensity);
        Assert.IsTrue(ofVapour.Pressure > vapour.Pressure);
        Assert.IsTrue(ofLiquid.Pressure < liquid.Pressure);
        foreach (SpinodalPoint point in new[] { ofVapour, ofLiquid })
        {
            PureFluidState uniform = fluid.StateAt(T, temperature, Property.MolarDensity, point.MolarDensity, Phase.Liquid);
            double slope = uniform.PartialDerivative(Property.Pressure, Property.MolarDensity, T);
            Assert.AreEqual(0, slope / (fluid.Constant(Property.GasConstant) * temperature), 1e-9);
            AssertAreClose(uniform.Pressure, point.Pressure, 1e-9);
            Assert.AreEqual(temperature, point.Temperature);
        }
    }

    [TestMethod]
    public void Both_limits_meet_at_the_critical_point()
    {
        PureFluidModel fluid = Fluid.LoadPure("CarbonDioxide");
        double critical = fluid.Constant(Property.CriticalMolarDensity);
        double last = double.PositiveInfinity;
        foreach (double distance in new[] { 10, 1, 0.1 })
        {
            (SpinodalPoint vapour, SpinodalPoint liquid) =
                fluid.SpinodalAt(fluid.Constant(Property.CriticalTemperature) - distance);

            double difference = liquid.MolarDensity - vapour.MolarDensity;
            Assert.IsTrue(difference < last);
            Assert.IsTrue(vapour.MolarDensity < critical && critical < liquid.MolarDensity);
            last = difference;
        }

        Assert.IsTrue(last < 0.25 * critical);
    }

    [TestMethod]
    [DataRow(700.0)]
    [DataRow(200.0)]
    public void Outside_of_the_boiling_curve_there_is_no_limit(double temperature) =>
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure("Water").SpinodalAt(temperature));

    /// <summary>The bubble pressure of this blend is above its dew pressure, and its equation rises steadily between them.</summary>
    [TestMethod]
    public void An_equation_without_an_unstable_range_is_refused_with_the_reason()
    {
        const double Temperature = 357.75; // The critical temperature is 359.3 K.
        PureFluidModel fluid = Fluid.LoadPure("R407C");
        (double vapour, double liquid) =
            (fluid.StateAt(T, Temperature, Q, 1).MolarDensity, fluid.StateAt(T, Temperature, Q, 0).MolarDensity);
        double[] pressures = [.. Enumerable.Range(0, 101).Select(i => fluid.StateAt(
            T, Temperature, Property.MolarDensity, vapour + (liquid - vapour) * i / 100, Phase.Liquid).Pressure)];
        Assert.IsTrue(pressures.Zip(pressures.Skip(1)).All(pair => pair.First < pair.Second));

        var error = Assert.ThrowsException<SolutionNotFoundException>(() => fluid.SpinodalAt(Temperature));

        StringAssert.Contains(error.Message, "no unstable range");
    }
}
