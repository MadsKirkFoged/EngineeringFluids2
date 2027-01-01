using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Proven errors of CoolProp 8.1.0 with the six blends that are treated as one fluid. docs/DIFFERENCES.md lists them
/// under the same references. Results of the original in the comments were recorded from its DLL.
/// </summary>
[TestClass]
public class CorrectedBlendDefectTests
{
    [TestMethod]
    public void Defect_03_17_7_equal_phases_have_no_slope_of_the_saturation_curve()
    {
        // The original divides two rounding errors: 2.178e-5 K/Pa at 2801477 Pa, but 2.453e-5 K/Pa at 2801478 Pa.
        PureFluidState vapour = Fluid.LoadPure("SES36").StateAt(T, 449.72281425239305, Q, 1);

        Assert.ThrowsException<PropertyNotAvailableException>(() => vapour.SaturationDerivative(T, P));
    }

    private static readonly string[] s_blends = ["Air", "R404A", "R407C", "R410A", "R507A", "SES36"];

    [TestMethod]
    [DataRow("R404A")]
    [DataRow("R507A")]
    [DataRow("R407C")]
    [DataRow("SES36")]
    public void Defect_03_17_1_enthalpy_and_entropy_of_a_boiling_blend_lead_back_to_it(string fluid)
    {
        // The original returns a stretched liquid 25 to 45 K hotter, with a pressure between -1.7 and -3.4 MPa.
        PureFluidModel blend = Fluid.LoadPure(fluid);
        double pressure = blend.StateAt(T, 280, Q, 0).Pressure;
        PureFluidState state = blend.StateAt(P, pressure, Q, 0.3);

        PureFluidState again = blend.StateAt(H, state[H], S, state[S]);

        AssertAreClose(pressure, again.Pressure, 1e-8);
        AssertAreClose(0.3, again.VapourQuality!.Value, 1e-8);
    }

    [TestMethod]
    public void Defect_03_17_3_density_and_quality_work_for_blends()
    {
        foreach (string fluid in s_blends)
        {
            PureFluidModel blend = Fluid.LoadPure(fluid);
            double pressure = 0.3 * blend.Constant(Property.CriticalPressure);
            foreach (double quality in new[] { 0, 0.5, 1 })
            {
                PureFluidState state = blend.StateAt(P, pressure, Q, quality);

                PureFluidState again = blend.StateAt(Rho, state.MolarDensity, Q, quality);

                AssertAreClose(pressure, again.Pressure, 1e-9, fluid);
            }
        }
    }

    [TestMethod]
    public void Defect_03_17_4_density_and_energies_work_for_boiling_blends()
    {
        foreach (string fluid in s_blends)
        {
            PureFluidModel blend = Fluid.LoadPure(fluid);
            double pressure = 0.3 * blend.Constant(Property.CriticalPressure);
            PureFluidState state = blend.StateAt(P, pressure, Q, 0.5);
            foreach (Property energy in new[] { H, S, U })
            {
                PureFluidState again = blend.StateAt(Rho, state.MolarDensity, energy, state[energy]);

                AssertAreClose(pressure, again.Pressure, 1e-9, $"{fluid}, {energy}");
                AssertAreClose(0.5, again.VapourQuality!.Value, 1e-9, $"{fluid}, {energy}");
            }
        }
    }

    [TestMethod]
    public void Defect_03_17_7_all_inputs_use_the_same_saturation_curves_of_a_blend()
    {
        // From temperature and density, the original gets 649887 Pa for this state of air. From the entropy of the
        // saturated vapour of R404A at 280 K it gets 277.40 K.
        PureFluidModel air = Fluid.LoadPure("Air");
        PureFluidState boiling = air.StateAt(P, 663_129, Q, 0.5);
        AssertAreClose(663_129, air.StateAt(T, boiling.Temperature, Rho, boiling.MolarDensity).Pressure, 1e-9);

        PureFluidModel blend = Fluid.LoadPure("R404A");
        double entropy = blend.StateAt(T, 280, Q, 1)[S];
        AssertAreClose(280, blend.StateAt(S, entropy, Q, 1).Temperature, 1e-9);
    }

    [TestMethod]
    public void Defect_03_17_7_a_blend_lighter_than_its_saturated_vapour_is_a_gas()
    {
        // The original returns a boiling fluid of 1296829 Pa.
        PureFluidModel blend = Fluid.LoadPure("SES36");
        const double Temperature = 408.9605746562922;
        const double Density = 582.422841355707;

        PureFluidState state = blend.StateAt(T, Temperature, Rho, Density);

        Assert.IsTrue(Density < blend.StateAt(T, Temperature, Q, 1).MolarDensity);
        Assert.AreEqual(Phase.Gas, state.Phase);
    }

    [TestMethod]
    public void Defect_03_17_7_a_blend_boils_close_to_its_critical_point()
    {
        // The original returns a uniform fluid of 3767996 Pa, although this is less than the bubble pressure.
        PureFluidState state = Fluid.LoadPure("Air").StateAt(T, 132.53057008422994, Rho, 10249.663823180354);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        AssertAreClose(3766931.0951555, state.Pressure, 1e-10);
        AssertAreClose(0.784580017034, state.VapourQuality!.Value, 1e-9);
    }

    [TestMethod]
    [DataRow("Air", 3785020, 3791945.65)]
    [DataRow("R404A", 3734800, 3734926.03)]
    [DataRow("R407C", 4631700, 4642902.11)]
    [DataRow("SES36", 2849000, 2849089.70)]
    public void Defect_03_17_7_the_boiling_temperature_belongs_to_the_pressure_up_to_the_highest_one(
        string fluid, double endOfCurve, double highest)
    {
        // The bubble pressure has a maximum shortly before the curve ends. There the original often returns a
        // temperature of another pressure: 345.253 K for R404A at 3734903 Pa, where its own curve has 3734164 Pa.
        PureFluidModel blend = Fluid.LoadPure(fluid);
        for (int i = 1; i <= 10; i++)
        {
            double pressure = endOfCurve + (highest - endOfCurve) * i / 10;

            PureFluidState boiling = blend.StateAt(P, pressure, Q, 0);

            AssertAreClose(pressure, blend.StateAt(T, boiling.Temperature, Q, 0).Pressure, 1e-9, $"{pressure} Pa");
        }

        Assert.ThrowsException<OutOfRangeException>(() => blend.StateAt(P, highest * 1.00001, Q, 0));
        Assert.ThrowsException<OutOfRangeException>(() => blend.StateAt(P, highest, Q, 1));
    }

    [TestMethod]
    public void Defect_03_17_7_air_follows_its_curves_up_to_their_end()
    {
        // In the last 1e-6 K, the original returns 11830.8 mol/m³ and 3802889.66 Pa. This pressure is higher than every boiling pressure
        // of air.
        PureFluidModel air = Fluid.LoadPure("Air");
        foreach (double quality in new[] { 0, 1 })
        {
            PureFluidState before = air.StateAt(T, 132.631198, Q, quality);
            PureFluidState end = air.StateAt(T, 132.6312, Q, quality);

            AssertAreClose(3785020, end.Pressure, 1e-12);
            AssertAreClose(before.MolarDensity, end.MolarDensity, 1e-3);
        }
    }

    [TestMethod]
    [DataRow("R404A", 345.27, 345.2714161, 4953.974262362083, 3734800)]
    [DataRow("R410A", 344.494, 344.4943434, 6344.44866522551, 4901200)]
    [DataRow("R507A", 343.765, 343.7658302, 4893.477052057208, 3704900)]
    public void Defect_03_17_7_a_blend_has_no_quality_above_the_end_of_its_curves(
        string fluid, double end, double above, double density, double pressure)
    {
        // At the end, the original has the same values. At the higher temperature it returns the critical density.
        PureFluidModel blend = Fluid.LoadPure(fluid);

        PureFluidState boiling = blend.StateAt(T, end, Q, 0);

        AssertAreClose(density, boiling.MolarDensity, 1e-10);
        AssertAreClose(pressure, boiling.Pressure, 1e-12);
        Assert.ThrowsException<OutOfRangeException>(() => blend.StateAt(T, above, Q, 0));
    }
    [TestMethod]
    [DataRow(132.37712967453885, 359.2864984611388, 4642313.694)]
    [DataRow(133, 359.32881859558, 4638895.0894615)]
    public void Defect_03_17_8_the_boiling_liquid_of_a_blend_is_found_from_its_entropy(
        double entropy, double temperature, double pressure)
    {
        // The liquid boils at a higher pressure than that at which the curves end.
        PureFluidState liquid = Fluid.LoadPure("R407C").StateAt(S, entropy, Q, 0);

        AssertAreClose(temperature, liquid.Temperature, 1e-10);
        AssertAreClose(pressure, liquid.Pressure, 1e-9);
        AssertAreClose(entropy, liquid[S], 1e-10);
    }

    [TestMethod]
    public void The_uniform_liquid_beside_the_bubble_curve_is_found_from_density_and_internal_energy()
    {
        PureFluidState liquid = Fluid.LoadPure("R407C").StateAt(
            Property.MassDensity, 518.7041902482996, Property.MassInternalEnergy, 364765.9395057147);

        AssertAreClose(359.16400445326525, liquid.Temperature, 1e-11);
        AssertAreClose(4641485.860026, liquid.Pressure, 1e-10);
    }
}
