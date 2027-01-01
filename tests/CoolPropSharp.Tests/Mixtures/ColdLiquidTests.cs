using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>
/// The equations give the pressure of a cold liquid as a tiny difference between large terms. Properties of a mixture must not
/// inherit this error, because the pressure of the state is known from the vapour.
/// </summary>
[TestClass]
public sealed class ColdLiquidTests
{
    /// <summary>Dew points at which the first drop has a pressure between 2E-5 Pa and 0.3 Pa.</summary>
    public static IEnumerable<object[]> DewPoints =>
    [
        ["Methane[0.9]&n-Butane[0.1]", 92.0],
        ["Methane[0.9]&n-Butane[0.1]", 100.0],
        ["Methane[0.9]&n-Butane[0.1]", 120.0],
        ["EOSLNG::Methane[0.9]&n-Butane[0.06]&Isopentane[0.04]", 100.0],
        ["SRK::Methane[0.9]&n-Butane[0.1]", 92.0],
        ["PR::Methane[0.9]&n-Butane[0.1]", 92.0],
    ];

    [TestMethod]
    [DynamicData(nameof(DewPoints))]
    public void The_slope_of_the_dew_line_agrees_with_neighbouring_states(string mixture, double temperature)
    {
        const double Step = 0.03;
        FluidModel model = Fluid.Load(mixture);
        double LogPressureAt(double t) => Math.Log(DewPointOf(model, t).Pressure);
        double near = LogPressureAt(temperature + Step) - LogPressureAt(temperature - Step);
        double far = LogPressureAt(temperature + 2 * Step) - LogPressureAt(temperature - 2 * Step);
        MixtureState state = DewPointOf(model, temperature);

        double expected = state.Pressure * (8 * near - far) / (12 * Step);

        Close.AssertAreClose(expected, state[Property.SaturationPressureSlope], 1e-8);
        Close.AssertAreClose(expected, state.SaturationDerivative(Property.Pressure, Property.Temperature), 1e-8);
    }

    /// <summary>f_i = x_i·phi_i·p by definition.</summary>
    [TestMethod]
    [DynamicData(nameof(DewPoints))]
    public void Fugacity_coefficients_belong_to_the_pressure_of_the_state(string mixture, double temperature)
    {
        MixtureState liquid = DewPointOf(Fluid.Load(mixture), temperature).Liquid!;
        for (int i = 0; i < liquid.Model.Composition.Count; i++)
        {
            double expected = liquid.FugacityOf(i) / (liquid.Model.Composition[i] * liquid.Pressure);

            Close.AssertAreClose(expected, liquid.FugacityCoefficientOf(i), 1e-13);
        }
    }

    private static MixtureState DewPointOf(FluidModel model, double temperature) =>
        (MixtureState)model.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1);
}
