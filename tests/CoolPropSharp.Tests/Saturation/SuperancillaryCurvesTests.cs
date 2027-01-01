using System.Text.Json;
using CoolPropSharp.Numerics;
using CoolPropSharp.Saturation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Saturation;

[TestClass]
public sealed class SuperancillaryCurvesTests
{
    private static readonly SuperancillaryCurves s_water = FluidDataFiles.SuperancillaryCurves("Water");

    [TestMethod]
    public void Water_gives_the_values_recorded_from_the_original_library()
    {
        // Printed by the CoolProp 8.1.0 DLL; see docs/behaviour/03-pure-flash.md, sections 2.1 and 19.
        Assert.AreEqual(101417.9966600156, s_water.AtTemperature(373.15).Pressure, 1e-9);
        Assert.AreEqual(245769.3455657737, s_water.AtTemperature(400).Pressure, 1e-9);
        Assert.AreEqual(52038.41760182553, s_water.AtTemperature(400).LiquidDensity, 1e-9);
        Assert.AreEqual(22038405.726921394, s_water.AtTemperature(647).Pressure, 1e-6);
        Assert.AreEqual(373.12429584766636, s_water.AtPressure(101325).Temperature, 1e-11);
        Assert.AreEqual(453.02800788167445, s_water.AtPressure(1e6).Temperature, 1e-11);

        Assert.AreEqual(647.0959999999873, s_water.CriticalTemperature, 1e-12);
        Assert.AreEqual(22063999.999997754, s_water.CriticalPressure, 1e-6);
        Assert.AreEqual(17873.72794440601, s_water.CriticalDensity, 1e-10);
    }

    [TestMethod]
    public void Every_fluid_reproduces_the_check_points_of_its_data_file()
    {
        // The check points were calculated from the equation of state with extended precision. The file also states how
        // far the curves are off, which is much at the lowest pressures; our result must be off by the same amount.
        foreach (string fluid in FluidDataFiles.FluidsWithSuperancillary)
        {
            SuperancillaryCurves curves = FluidDataFiles.SuperancillaryCurves(fluid);
            JsonElement checkPoints = FluidDataFiles.Superancillary(fluid).GetProperty("check_points");
            foreach (JsonElement point in checkPoints.EnumerateArray())
            {
                double Value(string key) => point.GetProperty(key).GetDouble();

                SaturationPoint actual = curves.AtTemperature(Value("T / K"));

                string where = $"{fluid} at {actual.Temperature} K";
                Assert.AreEqual(Value("p(SA)/p(mp)"), actual.Pressure / Value("p(mp) / Pa"), 1e-13, where);
                Assert.AreEqual(
                    Value("rho'(SA)/rho'(mp)"), actual.LiquidDensity / Value("rho'(mp) / mol/m^3"), 1e-13, where);
                Assert.AreEqual(
                    Value("rho''(SA)/rho''(mp)"), actual.VapourDensity / Value("rho''(mp) / mol/m^3"), 1e-13, where);
            }
        }
    }

    [TestMethod]
    public void Pressure_and_temperature_are_inverse_to_each_other_for_every_fluid()
    {
        foreach (string fluid in FluidDataFiles.FluidsWithSuperancillary)
        {
            SuperancillaryCurves curves = FluidDataFiles.SuperancillaryCurves(fluid);

            // The pressure curve of this fluid is dominated by rounding errors at lower temperatures.
            double lowest = fluid == "PropyleneGlycol" ? 230 : curves.LowestTemperature;
            foreach (double temperature in Spaced.Evenly(lowest, curves.Pressure.Upper, steps: 50))
            {
                double pressure = curves.AtTemperature(temperature).Pressure;

                double found = curves.AtPressure(pressure).Temperature;
                Assert.AreEqual(temperature, found, 1e-14 * temperature, $"{fluid}, {pressure} Pa");
            }
        }
    }

    [TestMethod]
    public void Water_near_its_largest_density_has_two_temperatures()
    {
        // Recorded from the CoolProp 8.1.0 DLL for 999.9 kg/m3; see docs/behaviour/03-pure-flash.md, section 11.3.
        const double MolarMass = 0.018015268;
        IReadOnlyList<double> temperatures = s_water.Liquid.Density.FindAll(999.9 / MolarMass);

        Assert.AreEqual(2, temperatures.Count);
        Assert.AreEqual(275.391, temperatures[0], 1e-3);
        Assert.AreEqual(278.942, temperatures[1], 1e-3);
    }

    [TestMethod]
    public void Every_density_on_the_curve_leads_back_to_its_temperature()
    {
        // This includes the joints between two pieces. The original finds no temperature for many of them, because the
        // end of one piece and the start of the next differ in the last digit.
        foreach (string fluid in FluidDataFiles.FluidsWithSuperancillary)
        {
            SuperancillaryCurves curves = FluidDataFiles.SuperancillaryCurves(fluid);
            foreach (ChebyshevCurve density in new[] { curves.Liquid.Density, curves.Vapour.Density })
            {
                foreach (ChebyshevSeries piece in density.Pieces)
                {
                    foreach (double temperature in new[] { piece.Lower, (piece.Lower + piece.Upper) / 2, piece.Upper })
                    {
                        IReadOnlyList<double> found = density.FindAll(density.At(temperature));

                        // Near the largest density of water a rounding error moves the temperature noticeably.
                        Assert.IsTrue(
                            found.Any(t => Math.Abs(t - temperature) < 1e-11 * temperature),
                            $"{fluid} at {temperature} K: found {string.Join(", ", found)}");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void Caloric_curves_follow_the_equation_of_state_and_can_be_inverted()
    {
        // A van der Waals fluid with a constant heat capacity stands in for the equation of state.
        const double R = 8.314462618;
        const double Attraction = 0.55;
        const double Covolume = 1.5e-5;
        var equations = new CaloricEquations(
            Enthalpy: (t, rho) =>
                (3 * R * t) + (R * t / (1 - (Covolume * rho))) - (2 * Attraction * rho),
            Entropy: (t, rho) => (3 * R * Math.Log(t)) + (R * Math.Log((1 / rho) - Covolume)),
            InternalEnergy: (t, rho) => (3 * R * t) - (Attraction * rho));
        SuperancillaryCurves curves = FluidDataFiles.SuperancillaryCurves("Water", equations);

        foreach (double temperature in new[] { 273.16, 300, 450.5, 640 })
        {
            foreach (SaturatedPhaseCurves phase in new[] { curves.Liquid, curves.Vapour })
            {
                double density = phase.Density.At(temperature);
                AssertCurve(phase.Enthalpy, equations.Enthalpy(temperature, density), temperature);
                AssertCurve(phase.Entropy, equations.Entropy(temperature, density), temperature);
                AssertCurve(phase.InternalEnergy, equations.InternalEnergy(temperature, density), temperature);
            }
        }
    }

    [TestMethod]
    public void Conditions_beyond_the_critical_point_are_refused()
    {
        var error = Assert.ThrowsException<OutOfRangeException>(() => s_water.AtTemperature(647.2));
        StringAssert.Contains(error.Message, "647.2 K");
        StringAssert.Contains(error.Message, "273.16 K");

        Assert.ThrowsException<OutOfRangeException>(() => s_water.AtPressure(22.1e6));
        Assert.ThrowsException<OutOfRangeException>(() => s_water.AtTemperature(double.NaN));
        Assert.ThrowsException<OutOfRangeException>(() => s_water.AtPressure(double.NaN));
    }

    [TestMethod]
    public void The_critical_point_itself_is_accepted()
    {
        SaturationPoint critical = s_water.AtPressure(s_water.CriticalPressure);

        Assert.AreEqual(s_water.CriticalTemperature, critical.Temperature, 1e-12);
        Assert.AreEqual(1, critical.LiquidDensity / critical.VapourDensity, 1e-6);
    }

    [TestMethod]
    public void Only_a_tenth_of_a_kelvin_below_the_triple_point_is_allowed()
    {
        // The original extrapolates without limit. For propane at 68 K, 17 K below its triple point, it returns
        // the impossible pressure of -1.09E-6 Pa.
        SuperancillaryCurves propane = FluidDataFiles.SuperancillaryCurves("n-Propane");
        Assert.IsTrue(propane.Pressure.At(0.8 * propane.LowestTemperature) < 0);
        Assert.ThrowsException<OutOfRangeException>(() => propane.AtTemperature(0.8 * propane.LowestTemperature));

        SaturationPoint slightlyBelow = s_water.AtTemperature(273.1);
        Assert.IsTrue(slightlyBelow.Pressure < s_water.LowestPressure);
        Assert.AreEqual(273.1, s_water.AtPressure(slightlyBelow.Pressure).Temperature, 1e-11);
        Assert.ThrowsException<OutOfRangeException>(() => s_water.AtTemperature(273));
        Assert.ThrowsException<OutOfRangeException>(() => s_water.AtPressure(600));
    }

    private static void AssertCurve(ChebyshevCurve curve, double expected, double temperature)
    {
        Assert.AreEqual(expected, curve.At(temperature), 1e-11 * Math.Abs(expected));
        Assert.IsTrue(
            curve.FindAll(curve.At(temperature)).Any(t => Math.Abs(t - temperature) < 1e-10),
            $"{temperature} K was not found again.");
    }
}
