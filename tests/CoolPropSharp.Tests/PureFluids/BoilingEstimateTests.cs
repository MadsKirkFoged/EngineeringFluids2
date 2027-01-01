using CoolPropSharp.PureFluids.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>An estimate must be so close to the boiling fluid that the search with the equation of state needs only few steps.</summary>
[TestClass]
public sealed class BoilingEstimateTests
{
    [TestMethod]
    [DataRow("Water")]
    [DataRow("Ammonia")]
    [DataRow("CarbonDioxide")]
    [DataRow("n-Pentane")]
    public void The_temperature_of_a_mixture_is_estimated_well(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        BoilingEstimate estimate = EstimateOf(fluid);
        double critical = fluid.Constant(Property.CriticalTemperature);
        foreach (double reducedTemperature in new[] { 0.75, 0.9, 0.99 })
        {
            foreach (double quality in new[] { 0.001, 0.3, 0.99 })
            {
                PureFluidState mixture = fluid.StateAt(T, reducedTemperature * critical, Q, quality);
                string what = $"{reducedTemperature}, {quality}";
                foreach (Property energy in new[] { H, S, U })
                {
                    double? found = estimate.AtDensity(mixture.MolarDensity, energy, mixture[energy]);
                    AssertAreClose(mixture.Temperature, found ?? double.NaN, 1e-7, $"{what}, {energy}");
                }

                double? byEntropy = estimate.AtEntropy(
                    mixture[H], mixture[S], 0.99 * mixture.Temperature, Math.Min(1.01 * mixture.Temperature, 0.9999 * critical));
                AssertAreClose(mixture.Temperature, byEntropy ?? double.NaN, 1e-7, what);
            }
        }
    }

    [TestMethod]
    public void There_is_no_estimate_for_a_single_phase_or_a_nearly_critical_mixture()
    {
        PureFluidModel fluid = Fluid.LoadPure("n-Propane");
        BoilingEstimate estimate = EstimateOf(fluid);
        double critical = fluid.Constant(Property.CriticalTemperature);
        PureFluidState[] states =
        [
            fluid.StateAt(T, 300, P, 1e5),
            fluid.StateAt(T, 300, P, 3e6),
            fluid.StateAt(T, 400, P, 6e6),
            fluid.StateAt(T, 0.99995 * critical, Q, 0.5),
        ];
        foreach (PureFluidState state in states)
        {
            Assert.IsNull(estimate.AtDensity(state.MolarDensity, H, state[H]), $"{state}");
        }
    }

    /// <summary>Near the critical point and without superancillary functions the search does without an estimate.</summary>
    [TestMethod]
    [DataRow(0.99995, true)]
    [DataRow(0.9, false)]
    public void A_mixture_without_an_estimate_is_found(double reducedTemperature, bool hasSuperancillaries)
    {
        PureFluidModel fluid = Fluid.LoadPure(
            "n-Propane", new PureFluidOptions { UseSuperancillaries = hasSuperancillaries });
        PureFluidState mixture = fluid.StateAt(
            T, reducedTemperature * fluid.Constant(Property.CriticalTemperature), Q, 0.4);

        PureFluidState byDensity = fluid.StateAt(Rho, mixture.MolarDensity, S, mixture[S]);
        PureFluidState byEntropy = fluid.StateAt(H, mixture[H], S, mixture[S]);

        AssertAreClose(mixture.Temperature, byDensity.Temperature, 1e-9);
        AssertAreClose(mixture.Temperature, byEntropy.Temperature, 1e-9);
    }

    private static BoilingEstimate EstimateOf(PureFluidModel fluid) =>
        fluid.Equations.Estimate ?? throw new AssertFailedException("The fluid has superancillary functions.");
}
