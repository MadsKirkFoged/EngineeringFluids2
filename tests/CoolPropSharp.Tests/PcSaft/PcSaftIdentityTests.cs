using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.PcSaft;

/// <summary>
/// Relations of thermodynamics between the outputs of a state. They hold for every equation of state, so they need no
/// reference values. All are relative to R T or to pressure.
/// </summary>
[TestClass]
public class PcSaftIdentityTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;

    private static IEnumerable<object[]> Samples => SampleMixtures.All.Select(sample => new object[] { sample.Name });

    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void The_fugacity_coefficients_add_up_to_the_residual_gibbs_energy(string name)
    {
        // Euler: sum x_i ln(phi_i) = g_res/(R T) - ln Z, in which g_res compares states of the same temperature and
        // volume.
        MixtureState state = StateOf(name);

        double sum = state.Model.Composition.Average(i => Math.Log(state.FugacityCoefficientOf(i)));

        double expected = GibbsOf(state);
        Assert.AreEqual(expected, sum, 1e-11 * Math.Max(1, Math.Abs(expected)));
    }

    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void The_gibbs_energy_changes_with_pressure_like_the_volume(string name)
    {
        // p d(g/RT)/dp = Z - 1 at constant temperature.
        MixtureState state = StateOf(name);
        double step = 1e-5 * state.MolarDensity;
        MixtureState higher = Uniform(state.Model, state.Temperature, state.MolarDensity + step);
        MixtureState lower = Uniform(state.Model, state.Temperature, state.MolarDensity - step);

        double slope = (GibbsOf(higher) - GibbsOf(lower)) / (higher.Pressure - lower.Pressure);

        double expected = state[Property.CompressibilityFactor] - 1;
        Assert.AreEqual(expected, slope * state.Pressure, 1e-5 * Math.Abs(expected));
    }

    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void The_gibbs_energy_changes_with_temperature_like_the_enthalpy(string name)
    {
        // Gibbs and Helmholtz: d(a)/dT = -u/(R T²) at constant density, where a = A_res/(R T) and u = h - (Z - 1) R T.
        MixtureState state = StateOf(name);
        double step = 1e-3 * state.Temperature;
        double AAt(double temperature) =>
            Uniform(state.Model, temperature, state.MolarDensity)[Property.ResidualHelmholtz];

        double slope = (8 * (AAt(state.Temperature + step) - AAt(state.Temperature - step))
            - (AAt(state.Temperature + 2 * step) - AAt(state.Temperature - 2 * step))) / (12 * step);

        double energyOfOneMole = state[Property.GasConstant] * state.Temperature;
        double u = state[Property.ResidualMolarEnthalpy] / energyOfOneMole - state[Property.CompressibilityFactor] + 1;
        Assert.AreEqual(u, -slope * state.Temperature, 1e-8 * Math.Abs(u));
    }

    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void Enthalpy_entropy_and_gibbs_energy_belong_together(string name)
    {
        MixtureState state = StateOf(name);

        double expected = state[Property.ResidualMolarEnthalpy] - state.Temperature * state[Property.ResidualMolarEntropy];

        double rounding = 1e-16 * state[Property.GasConstant] * state.Temperature;
        double tolerance = 1e-13 * Math.Abs(state[Property.ResidualMolarEnthalpy]) + rounding;
        Assert.AreEqual(expected, state[Property.ResidualMolarGibbsEnergy], tolerance);
    }

    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void A_fugacity_coefficient_is_the_change_of_the_gibbs_energy_when_a_component_is_added(string name)
    {
        // ln(phi_i) = d(n g/RT)/dn_i at constant temperature and pressure.
        MixtureState state = StateOf(name);
        double[] amounts = [.. state.Model.Composition];
        for (int i = 0; i < amounts.Length && amounts.Length > 1; i++)
        {
            double step = 1e-3 * amounts[i];
            double TotalAt(double change)
            {
                double[] changed = [.. amounts];
                changed[i] += change;
                MixtureModel model = state.Model.WithComposition(Composition.FromAmounts(changed));
                return changed.Sum() * GibbsOf(AtPressure(model, state));
            }

            double slope = (8 * (TotalAt(step) - TotalAt(-step)) - (TotalAt(2 * step) - TotalAt(-2 * step))) / (12 * step);

            double expected = Math.Log(state.FugacityCoefficientOf(i));
            Assert.AreEqual(expected, slope, 1e-7 * Math.Max(1, Math.Abs(expected)), $"component {i}");
        }
    }

    private static MixtureState StateOf(string name)
    {
        SampleMixtures.Sample sample = SampleMixtures.All.Single(candidate => candidate.Name == name);
        const double DensestGas = 100;
        return sample.Density < DensestGas
            ? Uniform(sample.Model, sample.Temperature, sample.Density)
            : sample.Model.StateAt(T, sample.Temperature, P, 3e7, Phase.Liquid);
    }

    private static MixtureState Uniform(MixtureModel model, double temperature, double density) =>
        model.StateAt(T, temperature, Property.MolarDensity, density, Phase.Liquid);

    /// <summary>
    /// The phase of another mixture with the temperature and the pressure of a state, and similar density.
    /// </summary>
    private static MixtureState AtPressure(MixtureModel model, MixtureState state) => model.StateAt(
        T, state.Temperature, P, state.Pressure, state.MolarDensity < 100
            ? Phase.Gas
            : Phase.Liquid);

    /// <summary>g_res/(R T) at constant temperature and pressure.</summary>
    private static double GibbsOf(MixtureState state) =>
        state[Property.ResidualMolarGibbsEnergy] / (state[Property.GasConstant] * state.Temperature)
        - Math.Log(state[Property.CompressibilityFactor]);
}
