using CoolPropSharp.Incompressible;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Incompressible;

/// <summary>Laws of thermodynamics that must hold for every liquid, whatever the original says.</summary>
[TestClass]
public class ConsistencyTests
{
    [TestMethod]
    public void Enthalpy_and_entropy_are_zero_at_20_degrees_and_one_atmosphere()
    {
        IEnumerable<IncompressibleModel> models = Liquids.AllModels().Where(model =>
            Liquids.LowestTemperatureOf(model) <= 293.15 && model.Liquid.MaximumTemperature >= 293.15);

        foreach (IncompressibleModel model in models)
        {
            IncompressibleState state = model.At(293.15, Liquids.Atmosphere);
            Assert.AreEqual(0, state.MassEnthalpy, 1e-8, $"{model}");
            Assert.AreEqual(0, state.MassEntropy, 1e-10, $"{model}");
        }
    }

    /// <summary>At constant pressure dh = T ds, at any pressure and in spite of 07-A10.5.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Enthalpy_and_entropy_belong_together_for_every_liquid(bool useOldFits)
    {
        foreach (IncompressibleState state in Liquids.AllStates(useOldFits))
        {
            double enthalpySlope = Liquids.Slope(T => state.Neighbour(T).MassEnthalpy, state.Temperature);
            double entropySlope = Liquids.Slope(T => state.Neighbour(T).MassEntropy, state.Temperature);

            Assert.AreEqual(
                enthalpySlope,
                state.Temperature * entropySlope,
                1e-7 * state.MassIsobaricHeatCapacity,
                state.Describe());
        }
    }

    /// <summary>
    /// Many liquids boil at zero pressure. But the enthalpy is linear in pressure, so the slope there follows from those
    /// at two higher pressures.
    /// </summary>
    [TestMethod]
    public void Heat_capacity_is_the_slope_of_the_enthalpy_at_zero_pressure()
    {
        foreach (IncompressibleState state in Liquids.AllStates().Where(s => s.Pressure <= 3e6))
        {
            double SlopeAt(double pressure) =>
                Liquids.Slope(T => state.Neighbour(T, pressure).MassEnthalpy, state.Temperature);
            double slopeAtZeroPressure = 2 * SlopeAt(state.Pressure) - SlopeAt(2 * state.Pressure);

            Close.AssertAreClose(state.MassIsobaricHeatCapacity, slopeAtZeroPressure, 1e-7, state.Describe());
        }
    }
    /// <summary>(dh/dp) = v - T (dv/dT) and (ds/dp) = -(dv/dT) at constant temperature.</summary>
    [TestMethod]
    public void Enthalpy_and_entropy_change_with_pressure_as_the_density_demands()
    {
        foreach (IncompressibleState state in Liquids.AllStates())
        {
            double volumeSlope = Liquids.Slope(T => 1 / state.Neighbour(T).MassDensity, state.Temperature);
            IncompressibleState compressed = state.Neighbour(pressure: 2 * state.Pressure);

            double expectedEnthalpy = state.Pressure * (1 / state.MassDensity - state.Temperature * volumeSlope);
            double expectedEntropy = -state.Pressure * volumeSlope;
            Assert.AreEqual(
                expectedEnthalpy,
                compressed.MassEnthalpy - state.MassEnthalpy,
                1e-8 * Math.Abs(expectedEnthalpy) + 1e-6,
                state.Describe());
            Assert.AreEqual(
                expectedEntropy,
                compressed.MassEntropy - state.MassEntropy,
                1e-8 * Math.Abs(expectedEntropy) + 1e-8,
                state.Describe());
        }
    }

    [TestMethod]
    public void Internal_energy_and_Prandtl_number_follow_their_definitions()
    {
        foreach (IncompressibleState state in Liquids.AllStates())
        {
            Assert.AreEqual(state.MassEnthalpy, state.MassInternalEnergy + state.Pressure / state.MassDensity, 1e-6);
            Assert.AreEqual(state.MassIsobaricHeatCapacity, state.MassIsochoricHeatCapacity);

            IncompressibleLiquid liquid = ((IncompressibleModel)state.Model).Liquid;
            if (liquid.HasViscosity && liquid.HasThermalConductivity && !HasImpossibleConductivity(state))
            {
                double definition = state.MassIsobaricHeatCapacity * state.Viscosity / state.ThermalConductivity;
                Close.AssertAreClose(definition, state[Property.PrandtlNumber], 1e-14, state.Describe());
            }
        }
    }

    /// <summary>
    /// The fast search for a temperature relies on this: where a curve counts as steady, it has the same direction everywhere,
    /// also between the temperatures at which the library looks at it.
    /// </summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Curves_that_count_as_steady_never_bend_back(bool useOldFits)
    {
        const int Points = 3000;
        foreach (IncompressibleModel model in Liquids.AllModels(useOldFits))
        {
            LiquidEquations equations = model.RequireEquations();
            (LiquidRange range, TemperatureSearch search) = (equations.Range, equations.Search);
            double highestPressure = Math.Min(search.HighestSteadyPressure, double.MaxValue);
            for (int i = 0; i <= Points; i++)
            {
                double temperature = range.LowestTemperature
                    + i * (range.HighestTemperature - range.LowestTemperature) / Points;
                string place = $"{model} at {temperature:R} K";

                Assert.IsTrue(
                    !search.DensityIsSteady || equations.Caloric.DensitySlopeAt(temperature) < 0, "density of " + place);
                Assert.IsTrue(
                    highestPressure == 0 || equations.Caloric.EntropySlopeAt(temperature, highestPressure) > 0,
                    "entropy of " + place);
            }
        }
    }

    [TestMethod]
    public void Density_viscosity_and_conductivity_are_positive_for_every_liquid()
    {
        foreach (IncompressibleState state in Liquids.AllStates())
        {
            IncompressibleLiquid liquid = ((IncompressibleModel)state.Model).Liquid;
            Assert.IsTrue(state.MassDensity > 0, state.Describe());
            Assert.IsTrue(!liquid.HasViscosity || state.Viscosity > 0, state.Describe());
            if (HasImpossibleConductivity(state))
            {
                Assert.ThrowsException<PropertyNotAvailableException>(() => state.ThermalConductivity, state.Describe());
            }
            else
            {
                Assert.IsTrue(!liquid.HasThermalConductivity || state.ThermalConductivity > 0, state.Describe());
            }
        }
    }

    /// <summary>The fit for the conductivity of MMG with 30 % is negative below 186 K. No other fit is.</summary>
    private static bool HasImpossibleConductivity(IncompressibleState state) => state.Model.Name == "MMG"
        && ((IncompressibleModel)state.Model).Fraction == 0.3 && state.Temperature < 186;
}
