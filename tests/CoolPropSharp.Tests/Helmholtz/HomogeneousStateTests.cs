using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Helmholtz;

/// <summary>
/// Checks the state equations of a uniform fluid with relations of thermodynamics, which hold for every fluid.
/// </summary>
[TestClass]
public sealed class HomogeneousStateTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property Rho = Property.MolarDensity;
    private const Property H = Property.MolarEnthalpy;
    private const Property S = Property.MolarEntropy;
    private const Property U = Property.MolarInternalEnergy;

    /// <summary>A gas, a liquid and a supercritical state of water.</summary>
    public static IEnumerable<object[]> States => [[500, 100], [350, 54_500], [700, 15_000]];

    [TestMethod]
    [DynamicData(nameof(States))]
    public void The_energies_differ_as_they_are_defined(double temperature, double density)
    {
        HomogeneousState state = WaterAt(temperature, density);

        AssertAreClose(state.InternalEnergy + state.Pressure / density, state.Enthalpy, 1e-12);
        AssertAreClose(state.Enthalpy - temperature * state.Entropy, state.GibbsEnergy, 1e-11);
        AssertAreClose(state.InternalEnergy - temperature * state.Entropy, state.HelmholtzEnergy, 1e-11);
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void Heat_capacities_and_speed_of_sound_are_slopes(double temperature, double density)
    {
        HomogeneousState state = WaterAt(temperature, density);

        AssertAreClose(state.PartialDerivative(U, T, Rho), state.IsochoricHeatCapacity, 1e-11);
        AssertAreClose(state.PartialDerivative(H, T, P), state.IsobaricHeatCapacity, 1e-11);
        double speedSquared = state.PartialDerivative(P, Property.MassDensity, S);
        AssertAreClose(Math.Sqrt(speedSquared), state.SpeedOfSound, 1e-11);
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void Maxwells_relation_connects_entropy_and_pressure(double temperature, double density)
    {
        // (ds/dv) at constant T = (dp/dT) at constant v, and dv = -d(rho) / rho².
        HomogeneousState state = WaterAt(temperature, density);

        double entropySlope = -density * density * state.PartialDerivative(S, Rho, T);

        AssertAreClose(state.PartialDerivative(P, T, Rho), entropySlope, 1e-11);
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void The_second_derivative_by_density_agrees_with_finite_differences(double temperature, double density)
    {
        double expected = Slope(rho => WaterAt(temperature, rho).GradientOf(P).Y, density);

        AssertAreClose(expected, WaterAt(temperature, density).SecondDensityDerivativeOf(P), 1e-6);
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void Gradients_agree_with_finite_differences(double temperature, double density)
    {
        HomogeneousState state = WaterAt(temperature, density);
        foreach (Property property in new[]
            { P, H, S, U, Property.MolarGibbsEnergy, Property.MolarIsobaricHeatCapacity, Property.SpeedOfSound })
        {
            double byTemperature = Slope(t => WaterAt(t, density)[property], temperature);
            double byDensity = Slope(rho => WaterAt(temperature, rho)[property], density);

            Gradient gradient = state.GradientOf(property);

            AssertAreClose(byTemperature, gradient.X, 1e-6, $"{property}, temperature");
            AssertAreClose(byDensity, gradient.Y, 1e-6, $"{property}, density");
        }
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void Curvatures_agree_with_finite_differences_of_the_gradients(double temperature, double density)
    {
        HomogeneousState state = WaterAt(temperature, density);
        foreach (Property property in new[] { P, H, S, U })
        {
            Curvature curvature = state.CurvatureOf(property);

            AssertIsSlope(t => WaterAt(t, density).GradientOf(property).X, temperature, curvature.XX);
            AssertIsSlope(rho => WaterAt(temperature, rho).GradientOf(property).X, density, curvature.XY);
            AssertIsSlope(rho => WaterAt(temperature, rho).GradientOf(property).Y, density, curvature.YY);

            void AssertIsSlope(Func<double, double> slope, double x, double actual) =>
                AssertAreClose(Slope(slope, x), actual, 1e-6, property.ToString());
        }
    }

    [TestMethod]
    public void The_pressure_alone_and_the_whole_state_agree()
    {
        PressureAndSlopes pressure = Water.PressureAt(700, 15_000);
        HomogeneousState state = Water.At(700, 15_000);

        AssertAreClose(state.Pressure, pressure.Pressure, 1e-13);
        AssertAreClose(state.PartialDerivative(P, Rho, T), pressure.First, 1e-12);
    }

    /// <summary>
    /// They are asked for before the whole state and after it, because then they come from the state. All must be the same numbers.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(States))]
    public void The_energies_alone_and_the_whole_state_are_the_same(double temperature, double density)
    {
        EquationAtTemperature isotherm = Water.AtTemperature(temperature);
        UniformEnergies before = isotherm.EnergiesAt(density);
        HomogeneousState state = isotherm.StateAt(density);
        UniformEnergies after = isotherm.EnergiesAt(density);

        foreach (Property energy in new[] { H, S, U, Property.MolarGibbsEnergy, Property.MolarHelmholtzEnergy })
        {
            Assert.AreEqual(state[energy], before[energy], 2e-15 * Math.Abs(state[energy]), $"{energy}");
            Assert.AreEqual(state[energy], after[energy], $"{energy}");
        }

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => before[P]);
        Assert.AreEqual(isotherm.ResidualAt(density), state.UsualResidual);
    }

    private static EquationOfState Water { get; } =
        EquationOfState.Create(FluidLibrary.Shipped.Find("Water").EquationOfState);

    private static HomogeneousState WaterAt(double temperature, double density) => Water.At(temperature, density);

    /// <summary>Central difference with an error proportional to the fourth power of the step.</summary>
    private static double Slope(Func<double, double> function, double x)
    {
        double step = 5e-4 * x;
        double near = function(x + step) - function(x - step);
        double far = function(x + 2 * step) - function(x - 2 * step);
        return (8 * near - far) / (12 * step);
    }

    private static void AssertAreClose(double expected, double actual, double tolerance, string what = "") =>
        Assert.AreEqual(expected, actual, tolerance * Math.Abs(expected), what);
}
