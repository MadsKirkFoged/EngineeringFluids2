using CoolPropSharp.Saturation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Saturation;

[TestClass]
public sealed class AncillaryCurveTests
{
    private static readonly string[] s_pressureAndDensityCurves = ["pS", "pL", "pV", "rhoL", "rhoV"];

    [TestMethod]
    public void The_three_power_law_forms_follow_their_definition()
    {
        // theta = 1 - 300/400 = 1/4, so the sum is 2 * (1/4)^0.5 - 3 * (1/4)^1 = 1/4.
        double Value(PowerLawForm form) => new PowerLawAncillary(form, 10, 400, [2, -3], [0.5, 1], 200, 400).At(300);

        Assert.AreEqual(12.5, Value(PowerLawForm.Linear), 1e-14);
        Assert.AreEqual(10 * Math.Exp(0.25), Value(PowerLawForm.Exponential), 1e-14);
        Assert.AreEqual(10 * Math.Exp(0.25 * 4 / 3), Value(PowerLawForm.ExponentialOverTemperature), 1e-14);
    }

    [TestMethod]
    public void The_rational_form_follows_its_definition()
    {
        var curve = new RationalAncillary([1, 2, 3], [4, 5], maximumError: 0.1, 1, 10);

        Assert.AreEqual((1 + (2 * 2) + (3 * 4)) / (4 + (5 * 2.0)), curve.At(2), 1e-15);
        Assert.AreEqual(2, curve.TemperatureAt(curve.At(2)), 1e-14);
    }

    [TestMethod]
    public void Ancillary_curves_agree_with_the_exact_saturation_curves_within_their_stated_accuracy()
    {
        foreach (string fluid in new[] { "Water", "R134a", "Nitrogen", "Methane", "n-Pentane" })
        {
            SuperancillaryCurves exact = FluidDataFiles.SuperancillaryCurves(fluid);
            double lowest = exact.LowestTemperature + 5;
            double highest = exact.CriticalTemperature - 5;
            foreach (double temperature in Spaced.Evenly(lowest, highest, steps: 10))
            {
                SaturationPoint point = exact.AtTemperature(temperature);

                AssertWithinStatedError(point.Pressure, "pS");
                AssertWithinStatedError(point.LiquidDensity, "rhoL");
                AssertWithinStatedError(point.VapourDensity, "rhoV");

                void AssertWithinStatedError(double expected, string key)
                {
                    double percentage = FluidDataFiles.Ancillaries(fluid)
                        .GetProperty(key).GetProperty("max_abserror_percentage").GetDouble();
                    double actual = FluidDataFiles.Ancillary(fluid, key).At(temperature);
                    Assert.AreEqual(1, actual / expected, percentage / 100, $"{fluid} {key} at {temperature} K");
                }
            }
        }
    }

    [TestMethod]
    [DataRow("Air")]
    [DataRow("R404A")]
    [DataRow("R407C")]
    [DataRow("R410A")]
    [DataRow("R507A")]
    [DataRow("SES36")]
    public void The_quick_search_finds_the_same_temperature_or_none(string fluid)
    {
        foreach (string key in new[] { "pL", "pV" })
        {
            AncillaryCurve curve = FluidDataFiles.Ancillary(fluid, key);
            double width = curve.HighestTemperature - curve.LowestTemperature;
            foreach (double temperature in Spaced.Evenly(
                curve.LowestTemperature + 0.001 * width, curve.HighestTemperature - 0.03 * width, steps: 100))
            {
                double? found = curve.QuickTemperatureAt(curve.At(temperature));

                Assert.IsNotNull(found, $"{key} at {temperature} K");
                Assert.AreEqual(temperature, found.Value, 1e-12 * temperature, $"{key} at {temperature} K");
            }

            Assert.IsNull(curve.QuickTemperatureAt(0.99 * curve.At(curve.LowestTemperature)), "too low");
            Assert.IsNull(curve.QuickTemperatureAt(1.1 * curve.At(curve.HighestTemperature)), "too high");
            Assert.IsNull(curve.QuickTemperatureAt(double.NaN));
        }
    }

    [TestMethod]
    public void The_temperature_is_found_again_from_every_pressure_and_vapour_density()
    {
        ForEachCurve((name, key, curve) =>
        {
            if (key == "rhoL")
            {
                return; // Not monotonic for every fluid; covered by the next test.
            }

            foreach (double temperature in TemperaturesOf(curve))
            {
                Assert.AreEqual(
                    temperature, curve.TemperatureAt(curve.At(temperature)), 1e-11 * temperature, $"{name} {key}");
            }
        });
    }

    [TestMethod]
    public void A_temperature_found_from_a_liquid_density_has_this_density()
    {
        ForEachCurve((name, key, curve) =>
        {
            foreach (double temperature in TemperaturesOf(curve))
            {
                double value = curve.At(temperature);
                Assert.AreEqual(1, curve.At(curve.TemperatureAt(value)) / value, 1e-11, $"{name} {key}");
            }
        });
    }

    [TestMethod]
    public void The_slope_is_the_derivative_of_the_curve()
    {
        ForEachCurve((name, key, curve) =>
        {
            foreach (double temperature in TemperaturesOf(curve).Skip(1).SkipLast(1))
            {
                double step = 1e-4 * temperature;
                double At(int steps) => curve.At(temperature + steps * step);
                double expected = (8 * (At(1) - At(-1)) - (At(2) - At(-2))) / (12 * step);
                double scale = Math.Abs(expected) + 1e-4 * Math.Abs(At(0)) / temperature;
                Assert.AreEqual(expected, curve.SlopeAt(temperature), 1e-6 * scale, $"{name} {key} at {temperature} K");
            }
        });
        var rational = new RationalAncillary([1, 2, 3], [4, 5], maximumError: 0.1, 1, 10);

        // The derivative of (1 + 2T + 3T²)/(4 + 5T) at 2 is (14·14 - 17·5)/14².
        Assert.AreEqual(111.0 / 196, rational.SlopeAt(2), 1e-15);
    }

    [TestMethod]
    public void The_reducing_value_belongs_to_the_reducing_temperature()
    {
        // The fit for water ends 1.5E-12 K below T_r, where the density is still 0.01 % off the critical density.
        Assert.AreEqual(647.096, FluidDataFiles.Ancillary("Water", "rhoL").TemperatureAt(17873.72799560906), 1e-12);
        Assert.AreEqual(647.096, FluidDataFiles.Ancillary("Water", "pS").TemperatureAt(22064000), 1e-11);
    }

    [TestMethod]
    [DataRow("Deuterium", Property.MolarDensity, 17130.54204609552, 38.3286)]
    [DataRow("MethylStearate", Property.Pressure, 1239002.538, 774.98957)]
    public void A_value_just_beyond_the_critical_end_of_the_fit_belongs_to_the_critical_point(
        string fluid, Property input, double value, double temperature)
    {
        // The temperatures were recorded from the DLL of CoolProp 8.1.0. It extrapolates by a few millikelvin.
        double actual = Fluid.LoadPure(fluid).SaturationAncillary(Property.Temperature, 0, input, value);

        Assert.AreEqual(temperature, actual, 0.015);
    }

    [TestMethod]
    public void A_pressure_below_the_fit_is_extrapolated()
    {
        AncillaryCurve pressure = FluidDataFiles.Ancillary("Air", "pL");
        double target = pressure.At(pressure.LowestTemperature) / 2;

        double temperature = pressure.TemperatureAt(target);

        Assert.AreEqual(56.62372187971787, temperature, 1e-9);
        Assert.AreEqual(target, pressure.At(temperature), 1e-9 * target);
    }

    /// <summary>
    /// The terms of these fits are ten thousand times larger than their sum, so rounding hides the last digits of the density. That
    /// must not make the search fail.
    /// </summary>
    [TestMethod]
    [DataRow("Air", 34000, 53.5673585025582)]
    [DataRow("Air", 36000, 41.56407601596792)]
    [DataRow("DiethylEther", 11000, 192.5845744632009)]
    [DataRow("R14", 22500, 67.21381354771118)]
    [DataRow("R14", 23000, 57.705212937677594)]
    public void A_liquid_density_below_the_fit_is_extrapolated_in_spite_of_rounding(
        string fluid, double density, double temperature)
    {
        Assert.AreEqual(temperature, FluidDataFiles.Ancillary(fluid, "rhoL").TemperatureAt(density), 1e-9 * temperature);
    }

    [TestMethod]
    public void Impossible_values_and_temperatures_are_refused()
    {
        AncillaryCurve pressure = FluidDataFiles.Ancillary("Water", "pS");

        var outOfRange = Assert.ThrowsException<OutOfRangeException>(() => pressure.At(650));
        StringAssert.Contains(outOfRange.Message, "650 K");

        var notFound = Assert.ThrowsException<SolutionNotFoundException>(() => pressure.TemperatureAt(3e7));
        StringAssert.Contains(notFound.Message, "30000000");
        Assert.ThrowsException<SolutionNotFoundException>(() => pressure.TemperatureAt(-1));
    }

    private static void ForEachCurve(Action<string, string, AncillaryCurve> action)
    {
        // The fits of R1224yd(Z) claim to start at 0 K, where they mean nothing.
        foreach (string fluid in FluidDataFiles.FluidNames.Where(name => name != "R1224yd(Z)"))
        {
            foreach (string key in s_pressureAndDensityCurves)
            {
                if (FluidDataFiles.Ancillaries(fluid).TryGetProperty(key, out _))
                {
                    action(fluid, key, FluidDataFiles.Ancillary(fluid, key));
                }
            }
        }
    }

    private static IEnumerable<double> TemperaturesOf(AncillaryCurve curve) =>
        Spaced.Evenly(curve.LowestTemperature, curve.HighestTemperature, steps: 20);
}
