using CoolPropSharp.Data.Reading;
using CoolPropSharp.Saturation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Saturation;

/// <summary>Tests the sublimation lines and the melting lines in <c>data/solids</c>.</summary>
[TestClass]
public sealed class SublimationLineTests
{
    /// <summary>All fluids with a sublimation line.</summary>
    public static IEnumerable<object[]> Fluids =>
        Fluid.Names.Where(name => Fluid.LoadPure(name).HasSublimationLine).Select(name => new object[] { name });

    [TestMethod]
    public void Seventeen_fluids_have_a_sublimation_line() => Assert.AreEqual(17, Fluids.Count());

    /// <summary>
    /// Water: IAPWS R14-08(2011), check value at 230 K. Heavy water: S. Herrig et al. (2018), check value at 245 K. Carbon dioxide: the
    /// normal sublimation temperature and the slope in NIST IR 8608 (2026).
    /// </summary>
    [TestMethod]
    public void The_check_values_of_the_publications_are_met()
    {
        Assert.AreEqual(8.94735, CoolProp.SublimationPressure("Water", 230), 5e-6);
        Assert.AreEqual(0.327390934e-4 * 1e6, CoolProp.SublimationPressure("HeavyWater", 245), 1e-7);
        Assert.AreEqual(194.6858, CoolProp.SublimationTemperature("CO2", 101325), 5e-5);
        double slope = (CoolProp.SublimationPressure("CO2-2026", 216.59) - CoolProp.SublimationPressure("CO2-2026", 216.58)) / 0.01;
        Assert.AreEqual(0.0354e6, slope, 50);
    }

    /// <summary>
    /// The difference in % between the end of the line and the triple point of the equation of state. The coefficients are those of
    /// the publications, so there is a small step.
    /// </summary>
    [TestMethod]
    [DataRow("Ammonia", 1.84)]
    [DataRow("Argon", -0.02)]
    [DataRow("CarbonDioxide", 0.00)]
    [DataRow("CarbonDioxide-2026", 0.00)]
    [DataRow("CarbonMonoxide", 0.15)]
    [DataRow("Ethane", 0.18)]
    [DataRow("Ethylene", 0.44)]
    [DataRow("HeavyWater", 0.00)]
    [DataRow("HydrogenSulfide", 0.57)]
    [DataRow("Krypton", -0.27)]
    [DataRow("Methane", 1.64)]
    [DataRow("Methanol", -0.72)]
    [DataRow("Neon", -0.18)]
    [DataRow("Nitrogen", -2.78)]
    [DataRow("Oxygen", 0.09)]
    [DataRow("Water", 0.00)]
    [DataRow("Xenon", 0.16)]
    public void The_line_ends_near_the_triple_point(string name, double step)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double end = LineOf(name).HighestTemperature;

        Assert.AreEqual(fluid.Constant(Property.TriplePointTemperature), end, 0.0012);
        double difference = fluid.SublimationPressureAt(end) / fluid.Constant(Property.TriplePointPressure) - 1;
        Assert.AreEqual(step, 100 * difference, 0.006);
    }

    [TestMethod]
    [DynamicData(nameof(Fluids))]
    public void Pressure_and_temperature_are_inverse_to_each_other(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        SublimationLine line = LineOf(name);
        double previous = 0;
        foreach (double temperature in Spaced.Evenly(line.LowestTemperature, line.HighestTemperature, steps: 97))
        {
            double pressure = fluid.SublimationPressureAt(temperature);

            Assert.IsTrue(pressure > previous, $"{temperature} K");
            Assert.AreEqual(temperature, fluid.SublimationTemperatureAt(pressure), 1e-10 * temperature);
            previous = pressure;
        }
    }

    /// <summary>
    /// The heat of sublimation follows from the slope. It is larger than the heat of vaporisation at the triple point, and it changes
    /// little on the way down. For carbon dioxide it is much larger, 1.6 times.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(Fluids))]
    public void The_heat_of_sublimation_is_plausible(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        SublimationLine line = LineOf(name);
        double gasConstant = fluid.Constant(Property.GasConstant);
        double triple = fluid.Constant(Property.TriplePointTemperature);
        double Enthalpy(double quality) =>
            fluid.StateAt(Property.Temperature, triple, Property.MolarQuality, quality)[Property.MolarEnthalpy];
        double vaporisation = Enthalpy(1) - Enthalpy(0);

        foreach (double temperature in Spaced.Evenly(line.LowestTemperature + 0.02, line.HighestTemperature - 0.02, steps: 40))
        {
            double rise = Math.Log(line.PressureAt(temperature + 0.01) / line.PressureAt(temperature - 0.01));
            double heat = gasConstant * rise / (1 / (temperature - 0.01) - 1 / (temperature + 0.01));
            if (Math.Abs(rise) < 1 && !IsJoint(name, temperature))
            {
                Assert.IsTrue(heat / vaporisation is > 1.0 and < 1.8, $"{heat / vaporisation} at {temperature} K");
            }
        }
    }

    [TestMethod]
    public void Conditions_beyond_the_ends_are_refused()
    {
        SublimationLine line = LineOf("Nitrogen");

        var temperatureError = Assert.ThrowsException<OutOfRangeException>(() => line.PressureAt(70));
        StringAssert.Contains(temperatureError.Message, "20 K to 63.151 K");
        Assert.ThrowsException<OutOfRangeException>(() => line.PressureAt(19));
        Assert.ThrowsException<OutOfRangeException>(() => line.PressureAt(double.NaN));
        Assert.ThrowsException<OutOfRangeException>(() => line.TemperatureAt(13000));
        Assert.ThrowsException<OutOfRangeException>(() => line.TemperatureAt(0));
        var missing = Assert.ThrowsException<PropertyNotAvailableException>(
            () => Fluid.LoadPure("R134a").SublimationPressureAt(150));
        StringAssert.Contains(missing.Message, "R134a");
    }

    /// <summary>
    /// The published lines end up to 0.0012 K and 2.8 % beside the triple point of the equation of state. The triple point itself
    /// belongs to the line all the same, but nothing beyond it.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(Fluids))]
    public void The_triple_point_of_the_fluid_belongs_to_the_line(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double temperature = fluid.Constant(Property.TriplePointTemperature);
        double pressure = fluid.Constant(Property.TriplePointPressure);

        Assert.AreEqual(pressure, fluid.SublimationPressureAt(temperature), 0.03 * pressure);
        Assert.AreEqual(temperature, fluid.SublimationTemperatureAt(pressure), 0.002 * temperature);
        Assert.ThrowsException<OutOfRangeException>(() => fluid.SublimationPressureAt(temperature + 0.002));
        Assert.ThrowsException<OutOfRangeException>(() => fluid.SublimationTemperatureAt(1.03 * pressure));
    }

    /// <summary>The two equations for nitrogen miss each other by 2 % at 35.61 K. A pressure in between has this temperature.</summary>
    [TestMethod]
    public void A_pressure_between_two_parts_has_the_temperature_of_the_joint()
    {
        SublimationLine line = LineOf("Nitrogen");

        Assert.AreEqual(35.61, line.TemperatureAt(0.49), 0.02);
    }

    /// <summary>
    /// Sulfur hexafluoride: slope at the triple point in A. H. Harvey (2017). Xenon: two of the measurements in R. D. Goodwin and
    /// L. A. Weber (1963), which their equation reproduces within 0.6 %. Ammonia: reference point of S. Ninet and F. Datchi (2008).
    /// </summary>
    [TestMethod]
    public void The_added_melting_lines_agree_with_their_publications()
    {
        double slope = (CoolProp.MeltingPressure("SF6", 223.565) - CoolProp.MeltingPressure("SF6", 223.555)) / 0.01;
        Assert.AreEqual(1.56e6, slope, 0.005e6);
        Assert.AreEqual(596.25 * 101325, CoolProp.MeltingPressure("Xenon", 184.004), 0.006 * 596.25 * 101325);
        Assert.AreEqual(1494.53 * 101325, CoolProp.MeltingPressure("Xenon", 215.26), 0.006 * 1494.53 * 101325);
        Assert.AreEqual(0.307e9 + 1.135e9 * (Math.Pow(300 / 217.34, 1.510) - 1), CoolProp.MeltingPressure("Ammonia", 300), 1);
        Assert.AreEqual(195.48 * Math.Exp(4e-5 * 1000), CoolProp.MeltingTemperature("Ammonia", 1000 * 101325), 1e-9);
    }

    [TestMethod]
    [DataRow("Ammonia")]
    [DataRow("SulfurHexafluoride")]
    [DataRow("Xenon")]
    public void An_added_melting_line_has_no_gap_and_no_effect_on_states(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        MeltingLine line = SaturationFactory.CreateMeltingLine(SolidLinesFile.Find(name)!.MeltingLine!);
        foreach (double temperature in Spaced.Evenly(line.Start.Temperature, line.End.Temperature, steps: 60))
        {
            Assert.AreEqual(temperature, fluid.MeltingTemperatureAt(fluid.MeltingPressureAt(temperature)), 1e-6 * temperature);
        }

        double cold = fluid.Constant(Property.TriplePointTemperature) + 1;
        double pressure = 1.5 * fluid.MeltingPressureAt(cold);
        Assert.IsNull(fluid.Equations.MeltingLine);
        Assert.IsTrue(fluid.IsSolidAt(cold, pressure));
        Assert.AreEqual(
            pressure, fluid.StateAt(Property.Temperature, cold, Property.Pressure, pressure).Pressure, 1e-6 * pressure);
    }

    private static SublimationLine LineOf(string name) =>
        SaturationFactory.CreateSublimationLine(SolidLinesFile.Find(name)!.SublimationLine!);

    private static bool IsJoint(string name, double temperature) => SolidLinesFile.Find(name)!.SublimationLine!.Segments
        .Any(part => Math.Abs(part.MaximumTemperature - temperature) < 0.02);
}
