using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// The equation for nitrogen trifluoride was published as a pressure with 32 terms. The fluid file has its integral, the Helmholtz
/// energy. It loses its meaning at a lower density than other equations: in the cold liquid already 3 % above that of saturation.
/// </summary>
[TestClass]
public class NitrogenTrifluorideTests
{
    /// <summary>Factor from atm to MPa.</summary>
    private const double Atmosphere = 0.101325;

    [TestMethod]
    public void The_Helmholtz_energy_gives_the_published_pressure()
    {
        using JsonDocument file = JsonDocument.Parse(Fluid.DataFileOf("NF3"));
        JsonElement published = file.RootElement.GetProperty("PUBLISHED_PRESSURE_EQUATION");
        double[] g = [.. published.GetProperty("G").EnumerateArray().Select(number => number.GetDouble())];
        double gasConstant = published.GetProperty("gas_constant").GetDouble() * Atmosphere;
        double gamma = published.GetProperty("gamma").GetDouble();
        PureFluidModel fluid = Fluid.LoadPure("NF3");

        foreach (double temperature in new[] { 70, 120, 180, 233, 240, 300, 500.0 })
        {
            foreach (double density in new[] { 0.01, 1, 5, 8, 14, 20, 26 })
            {
                double expected = PublishedPressure(g, gasConstant, gamma, temperature, density);
                double actual = fluid.Equations.Equation.PressureAt(temperature, density * 1e3).Pressure * 1e-6;

                // Large terms cancel in the cold liquid, so the sum has fewer digits than its terms.
                Assert.AreEqual(expected, actual, 1e-10 * gasConstant * temperature * density,
                    $"{temperature} K and {density} mol/L");
            }
        }
    }

    /// <summary>B. A. Younglove, NBS TN 1048 (1982), table of fixed points.</summary>
    [TestMethod]
    public void The_triple_point_is_that_of_the_report()
    {
        PureFluidState liquid = Fluid.LoadPure("NF3").StateAt(Property.Temperature, 66.36, Property.MolarQuality, 0);

        AssertAreClose(26320, liquid.MolarDensity, 1e-4);
        AssertAreClose(0.185425, liquid.Pressure, 0.01);
    }

    [TestMethod]
    [DataRow(67.5, 5e6)]
    [DataRow(68, 8e6)]
    [DataRow(70.5, 20e6)]
    [DataRow(76, 4.7e6)]
    [DataRow(88, 12e6)]
    [DataRow(104, 42e6)]
    public void The_cold_liquid_under_pressure_is_found_from_all_inputs(double temperature, double pressure)
    {
        PureFluidModel fluid = Fluid.LoadPure("NF3");

        PureFluidState liquid = fluid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        Assert.IsTrue(liquid.MolarDensity is > 24_900 and < 27_000, $"{liquid.MolarDensity} mol/m³");
        AssertAreClose(pressure, fluid.Equations.Equation.PressureAt(temperature, liquid.MolarDensity).Pressure, 1e-6);
        AssertPressureAndAnyOtherGive(liquid, fluid);
    }

    /// <summary>At 49 MPa the liquid freezes at 75.1 K, but at 75.5 K the pressure of the equation does not exceed 44 MPa.</summary>
    [TestMethod]
    public void Pressures_that_the_equation_does_not_reach_are_refused() => Assert.ThrowsException<SolutionNotFoundException>(
        () => Fluid.LoadPure("NF3").StateAt(Property.Temperature, 75.5, Property.Pressure, 49e6));

    [TestMethod]
    [DataRow(484, 0.099)]
    [DataRow(498, 0.0074)]
    public void A_hot_thin_gas_is_found_from_all_inputs(double temperature, double pressure)
    {
        PureFluidModel fluid = Fluid.LoadPure("NF3");

        AssertPressureAndAnyOtherGive(fluid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure), fluid);
    }

    private static void AssertPressureAndAnyOtherGive(PureFluidState expected, PureFluidModel fluid)
    {
        foreach (Property other in new[]
        {
            Property.MolarDensity, Property.MolarEnthalpy, Property.MolarEntropy, Property.MolarInternalEnergy,
        })
        {
            PureFluidState actual = fluid.StateAt(Property.Pressure, expected.Pressure, other, expected[other]);
            AssertAreClose(expected.Temperature, actual.Temperature, 1e-6, $"temperature from pressure and {other}");
        }
    }

    /// <param name="g">The coefficients G(1) to G(32), counted from zero here.</param>
    /// <param name="gasConstant">In MPa·L/(mol·K).</param>
    /// <param name="gamma">In L²/mol².</param>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/L.</param>
    /// <returns>Pressure in MPa.</returns>
    private static double PublishedPressure(double[] g, double gasConstant, double gamma, double temperature, double density)
    {
        double t = temperature;
        double Power(int n) => Math.Pow(density, n);
        double virial = Power(1) * gasConstant * t
            + Power(2) * (g[0] * t + g[1] * Math.Sqrt(t) + g[2] + g[3] / t + g[4] / (t * t))
            + Power(3) * (g[5] * t + g[6] + g[7] / t + g[8] / (t * t))
            + Power(4) * (g[9] * t + g[10] + g[11] / t)
            + Power(5) * g[12]
            + Power(6) * (g[13] / t + g[14] / (t * t))
            + Power(7) * g[15] / t
            + Power(8) * (g[16] / t + g[17] / (t * t))
            + Power(9) * g[18] / (t * t);
        double damped = Power(3) * (g[19] / (t * t) + g[20] / Math.Pow(t, 3))
            + Power(5) * (g[21] / (t * t) + g[22] / Math.Pow(t, 4))
            + Power(7) * (g[23] / (t * t) + g[24] / Math.Pow(t, 3))
            + Power(9) * (g[25] / (t * t) + g[26] / Math.Pow(t, 4))
            + Power(11) * (g[27] / (t * t) + g[28] / Math.Pow(t, 3))
            + Power(13) * (g[29] / (t * t) + g[30] / Math.Pow(t, 3) + g[31] / Math.Pow(t, 4));
        return virial + Math.Exp(gamma * density * density) * damped;
    }
}
