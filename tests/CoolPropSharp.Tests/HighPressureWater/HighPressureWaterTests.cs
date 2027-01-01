using CoolPropSharp.HighPressureWater;
using CoolPropSharp.Water97;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.HighPressureWater;

/// <summary>The model of Bollengier, Brown and Shaw for liquid water up to 2300 MPa.</summary>
[TestClass]
public class HighPressureWaterTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;

    private static readonly HighPressureWaterModel s_water = new();

    [TestMethod]
    public void Properties_agree_with_the_table_of_the_authors()
    {
        // Half a unit of the last printed digit is 6e-6 of the smallest number, plus the rounding in the coefficients.
        const double PrintedDigits = 1e-5;

        foreach (PublishedProperties published in PublishedProperties.All)
        {
            HighPressureWaterState water = s_water.StateAt(T, published.Temperature, P, published.Pressure);

            string condition = $"{published.Temperature} K, {published.Pressure} Pa";
            AssertAreClose(published.Density, water[Property.MassDensity], PrintedDigits, condition);
            AssertAreClose(
                published.HeatCapacity, water[Property.MassIsobaricHeatCapacity], PrintedDigits, condition);
            AssertAreClose(published.SpeedOfSound, water[Property.SpeedOfSound], PrintedDigits, condition);
        }
    }

    /// <summary>Recorded from the DLL of CoolProp 8.1.0: docs/behaviour/07-incompressible-if97.md, C5.</summary>
    [TestMethod]
    [DataRow(
        240, 1e5, 978.9021912074293, -148765.60841903492,
        -582.2595672048145, 5279.709038279241, 4414.814879706626, 1154.4854871756058)]
    [DataRow(
        273.15, 101325, 999.8429453490289, 131.65097269550154,
        0.11059551762477114, 4217.774846891053, 4215.312821773866, 1401.4498899905043)]
    [DataRow(
        300, 1e5, 996.5563894998254, 112649.42694736081,
        393.05569703511395, 4180.596289510455, 4130.129072473864, 1501.7005310007373)]
    [DataRow(
        300, 1e8, 1037.1787472344877, 201446.09112712758,
        361.73910208102035, 3979.176892068956, 3875.1272564577007, 1668.7209200596333)]
    [DataRow(
        350, 5e8, 1122.7010153454098, 709626.0477799063,
        792.585695747214, 3781.987834232064, 3431.990767623548, 2263.4448078737687)]
    [DataRow(
        400, 1e9, 1187.2503532397855, 1256758.8732668918,
        1099.7922021401162, 3666.641807096712, 3224.92192480232, 2723.4273931544562)]
    [DataRow(
        260, 1.6e9, 1342.6200218324382, 1140831.4969497428,
        -712.2656086419555, 2709.362738658663, 2143.771842044169, 3277.80405466625)]
    [DataRow(
        500, 2.2e9, 1288.6048774486064, 2434958.547214034,
        1571.2919154376057, 3539.5230809737595, 3111.871138474068, 3402.272113876921)]
    public void Properties_agree_with_the_original(
        double temperature,
        double pressure,
        double density,
        double enthalpy,
        double entropy,
        double cp,
        double cv,
        double speedOfSound)
    {
        HighPressureWaterState water = s_water.StateAt(T, temperature, P, pressure);

        const double Rounding = 2e-11;
        AssertAreClose(density, water[Property.MassDensity], Rounding, "rho");
        Assert.AreEqual(enthalpy, water[Property.MassEnthalpy], Rounding * 1e6, "h");
        Assert.AreEqual(entropy, water[Property.MassEntropy], Rounding * 1e4, "s");
        AssertAreClose(cp, water[Property.MassIsobaricHeatCapacity], Rounding, "cp");
        AssertAreClose(cv, water[Property.MassIsochoricHeatCapacity], Rounding, "cv");
        AssertAreClose(speedOfSound, water[Property.SpeedOfSound], Rounding, "w");
        Assert.AreEqual(Phase.Liquid, water.Phase);
        Assert.IsNull(water.VapourQuality);
    }

    [TestMethod]
    [DataRow(260, 1e5)]
    [DataRow(300, 3e8)]
    [DataRow(450, 2e9)]
    public void The_properties_are_derivatives_of_each_other(double temperature, double pressure)
    {
        const double DT = 0.01;
        double dp = Math.Min(1e5, 0.1 * pressure);
        UniformWater water = GibbsEnergySurface.At(temperature, pressure);
        UniformWater hotter = GibbsEnergySurface.At(temperature + DT, pressure);
        UniformWater colder = GibbsEnergySurface.At(temperature - DT, pressure);
        UniformWater denser = GibbsEnergySurface.At(temperature, pressure + dp);
        UniformWater thinner = GibbsEnergySurface.At(temperature, pressure - dp);

        double cp = (hotter.Enthalpy - colder.Enthalpy) / (2 * DT);
        double expansion = (1 / hotter.Density - 1 / colder.Density) / (2 * DT);
        double compression = (1 / denser.Density - 1 / thinner.Density) / (2 * dp);
        double cv = cp + temperature * expansion * expansion / compression;
        double enthalpyPerPressure = 1 / water.Density - temperature * expansion;

        const double Tolerance = 1e-5;
        AssertAreClose(cp, water.IsobaricHeatCapacity, Tolerance, "cp");
        AssertAreClose(cv, water.IsochoricHeatCapacity, Tolerance, "cv");
        AssertAreClose(
            Math.Sqrt(-cp / cv / compression) / water.Density, water.SpeedOfSound, Tolerance, "w");
        AssertAreClose(
            enthalpyPerPressure, (denser.Enthalpy - thinner.Enthalpy) / (2 * dp), Tolerance, "dh/dp");
    }

    [TestMethod]
    [DataRow(240, 0)]
    [DataRow(500, 0)]
    [DataRow(500, 2300.5999999999995e6)]
    [DataRow(255.01, 2300.5999999999995e6)]
    [DataRow(240, 1499.9e6)]
    public void The_limits_belong_to_the_range(double temperature, double pressure) =>
        Assert.IsTrue(s_water.StateAt(T, temperature, P, pressure).MolarDensity > 0);

    [TestMethod]
    [DataRow(239.9, 1e5)]
    [DataRow(500.1, 1e5)]
    [DataRow(300, -1)]
    [DataRow(300, 2301e6)]
    [DataRow(255, 1500e6, DisplayName = "the corner without measurements")]
    [DataRow(double.NaN, 1e5)]
    [DataRow(300, double.NaN)]
    public void Outside_of_the_range_there_is_no_state(double temperature, double pressure) =>
        Assert.ThrowsException<OutOfRangeException>(() => s_water.StateAt(T, temperature, P, pressure));

    [TestMethod]
    public void The_message_about_a_pressure_out_of_range_counts_in_megapascals()
    {
        var error = Assert.ThrowsException<OutOfRangeException>(() => s_water.StateAt(T, 300, P, 3e9));

        StringAssert.Contains(error.Message, "from 0 to 2300.6 MPa, not at 300 K and 3000 MPa.");
    }

    [TestMethod]
    public void Only_temperature_and_pressure_are_possible_inputs()
    {
        Assert.ThrowsException<UnsupportedInputException>(() => s_water.StateAt(T, 300, Property.MassQuality, 0));
        Assert.ThrowsException<UnsupportedInputException>(() => s_water.StateAt(T, 300, P, 1e8, Phase.Liquid));
        Assert.AreEqual(
            s_water.StateAt(T, 300, P, 1e8).MolarDensity, s_water.StateAt(P, 1e8, T, 300).MolarDensity);
    }

    [TestMethod]
    public void Properties_that_the_model_does_not_describe_are_refused()
    {
        HighPressureWaterState water = s_water.StateAt(T, 300, P, 1e8);

        foreach (Property property in new[]
        {
            Property.Viscosity, Property.ThermalConductivity, Property.SurfaceTension, Property.MassQuality,
            Property.CriticalTemperature, Property.AcentricFactor, Property.TriplePointPressure,
        })
        {
            Assert.ThrowsException<PropertyNotAvailableException>(() => water[property], property.ToString());
        }
    }

    [TestMethod]
    public void The_backend_is_chosen_with_the_fluid_string()
    {
        AssertAreClose(1037.17875, CoolProp.PropsSI("Dmass", "T", 300, "P", 1e8, "BOLLENGIER::Water"), 1e-8);
        Assert.ThrowsException<UnknownFluidException>(
            () => CoolProp.PropsSI("Dmass", "T", 300, "P", 1e8, "BOLLENGIER::Ammonia"));
    }

    /// <summary>Recorded from the DLL of CoolProp 8.1.0.</summary>
    [TestMethod]
    [DataRow(Property.MolarMass, 0.018015268)]
    [DataRow(Property.GasConstant, 8.31446261815324)]
    [DataRow(Property.TriplePointTemperature, 273.16)]
    [DataRow(Property.MinimumTemperature, 240)]
    [DataRow(Property.MaximumTemperature, 500)]
    [DataRow(Property.MaximumPressure, 2300599999.9999995)]
    public void The_constants_are_those_of_the_original(Property constant, double value) =>
        AssertAreClose(value, s_water.Constant(constant), 1e-15);

    /// <summary>A sum of B-splines with equal weights is constant, so its derivatives vanish.</summary>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1.5)]
    [DataRow(2)]
    [DataRow(4)]
    public void The_splines_add_up_to_one(double x)
    {
        var basis = new SplineBasis([0, 0, 0, 0, 0, 0, 1, 2, 3.5, 4, 4, 4, 4, 4, 4]);

        SplineFunctions functions = basis.At(x);

        Assert.AreEqual(1, functions.Values.Sum(), 1e-14);
        Assert.AreEqual(0, functions.Slopes.Sum(), 1e-12);
        Assert.AreEqual(0, functions.Curvatures.Sum(), 1e-11);
        Assert.IsTrue(functions.Values.All(value => value >= 0));
    }
}
