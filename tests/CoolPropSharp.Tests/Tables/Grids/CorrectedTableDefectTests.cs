using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>
/// Errors of CoolProp 8.1.0 that are corrected here. The numbers of the original come from its DLL, with its usual grid of 200
/// columns and rows. The proofs are in docs/DIFFERENCES.md under the same references.
/// </summary>
[TestClass]
public sealed class CorrectedTableDefectTests
{
    private static GridTableModel Water => SampleTables.UsualWater(TableInterpolation.Bicubic);

    [TestMethod]
    [DataRow(TableInterpolation.Bicubic, 220184, 386.533, 52153)]
    [DataRow(TableInterpolation.TaylorSeries, 3530.34, 293.808, 1.448)]
    public void Defect_09_B1_a_liquid_is_never_interpolated_together_with_its_vapour(
        TableInterpolation method, double pressure, double temperature, double wrongDensity)
    {
        GridTableModel water = SampleTables.UsualWater(method);
        double expected = water.Source.StateAt(P, pressure, T, temperature).MolarDensity;

        double density = water.StateAt(P, pressure, T, temperature).MolarDensity;

        Close.AssertAreClose(expected, density, method == TableInterpolation.Bicubic ? 1e-6 : 1e-4);
        Assert.IsTrue(Math.Abs(wrongDensity / expected - 1) > 0.009);
    }

    [TestMethod]
    [DataRow(200, 43.36)]
    public void Defect_09_S1_a_blend_below_its_bubble_point_is_liquid(double temperature, double wrongDensity)
    {
        GridTableModel refrigerant = SampleTables.Refrigerant(TableInterpolation.Bicubic);
        double expected = refrigerant.Source.StateAt(P, 1e5, T, temperature).MolarDensity;

        Close.AssertAreClose(expected, refrigerant.StateAt(P, 1e5, T, temperature).MolarDensity, 1e-5);
        Assert.IsTrue(expected > 400 * wrongDensity);
    }

    [TestMethod]
    [DataRow(S)]
    [DataRow(U)]
    [DataRow(Rho)]
    public void Defect_09_T1_the_state_lies_in_the_cell_whose_polynomial_gives_it(Property known)
    {
        // From entropy, the original returns -3042.8 K. From density, it returns -1.07e8 K.
        FluidState expected = Water.Source.StateAt(P, 35039.5, T, 276.709);

        GridTableState state = Water.StateAt(P, 35039.5, known, expected[known]);

        Close.AssertAreClose(276.709, state.Temperature, known == Rho ? 1e-2 : 1e-5);
    }

    [TestMethod]
    public void Defect_09_T2_the_pressure_of_a_liquid_is_not_negative()
    {
        // The original returns -1.3e9 Pa for this density of liquid water.
        const double Temperature = 280.685;
        FluidState boiling = Water.Source.StateAt(T, Temperature, Q, 0);

        FluidState compressed = Water.Source.StateAt(T, Temperature, P, 5e5);
        GridTableState state = Water.StateAt(T, Temperature, Rho, compressed.MolarDensity);

        Close.AssertAreClose(5e5, state.Pressure, 0.05);
        Close.AssertAreClose(
            boiling.MolarDensity, Water.StateAt(T, Temperature, Rho, 1.000001 * boiling.MolarDensity).MolarDensity, 1e-4);
    }

    [TestMethod]
    public void Defect_09_T3_the_splined_density_ends_smoothly()
    {
        // The original gives a slope of -0.1017 kg²/(m³·kJ) at the end of this spline, but the mixture has -0.08462 there.
        const double End = 0.3;
        const double Step = 1e-6; // Small, because the spline bends strongly.
        var start = (SaturatedTableState)Water.StateAt(P, 1e6, Q, 0);

        double before = SplinedDensityAt(End - Step);
        double atEnd = SplinedDensityAt(End);
        double mixture = Water.StateAt(P, 1e6, Q, End).MolarDensity;
        double mixtureBefore = Water.StateAt(P, 1e6, Q, End - Step).MolarDensity;

        Close.AssertAreClose(mixture, atEnd, 1e-6);
        Close.AssertAreClose(mixture - mixtureBefore, atEnd - before, 1e-3);
        Assert.IsTrue(start.SplinedDensity(End).MolarDensity > mixture);

        static double SplinedDensityAt(double quality) =>
            ((SaturatedTableState)Water.StateAt(P, 1e6, Q, quality)).SplinedDensity(End).MolarDensity;
    }

    [TestMethod]
    public void Defect_09_T4_the_ideal_gas_and_the_surface_tension_belong_to_the_temperature_of_the_state()
    {
        // The original uses the last temperature that its own source model had: 2390.33 J/(mol·K) for this steam, and no surface
        // tension at all for boiling water.
        const Property IdealHeatCapacity = Property.IdealGasMolarIsobaricHeatCapacity;
        FluidState steam = Water.Source.StateAt(P, 1e5, H, 50_000);
        FluidState boiling = Water.Source.StateAt(P, 1e6, Q, 0.5);

        Close.AssertAreClose(steam[IdealHeatCapacity], Water.StateAt(P, 1e5, H, 50_000)[IdealHeatCapacity], 1e-6);
        Close.AssertAreClose(
            boiling[Property.SurfaceTension], Water.StateAt(P, 1e6, Q, 0.5)[Property.SurfaceTension], 1e-6);
    }

    [TestMethod]
    [DataRow(Property.Viscosity)]
    [DataRow(Property.ThermalConductivity)]
    public void Defect_09_T6_transport_properties_come_from_the_cell_around_the_state(Property property)
    {
        // For Taylor series, the original uses the cell to the upper right of the nearest point, even if the state is at the
        // lower left of it. At the edge of the table, or beside a hole, it returns NaN.
        GridTableModel water = SampleTables.UsualWater(TableInterpolation.TaylorSeries);
        (double, double)[] places = [(383.9894, 9.72227e8), (287.4405, 2751.45), (438.7952, 744101)];
        foreach ((double temperature, double pressure) in places)
        {
            FluidState expected = water.Source.StateAt(T, temperature, P, pressure);

            Close.AssertAreClose(expected[property], water.StateAt(T, temperature, P, pressure)[property], 1e-2);
            Close.AssertAreClose(expected[property], water.StateAt(P, pressure, S, expected[S])[property], 5e-2);
        }
    }

    [TestMethod]
    [DataRow(Property.IsobaricExpansionCoefficient)]
    [DataRow(Property.IsothermalCompressibility)]
    [DataRow(Property.IsentropicExpansionCoefficient)]
    public void Defect_09_T7_a_property_does_not_depend_on_which_one_was_asked_for_before(Property property)
    {
        // Above the critical pressure, the original returns 0, 0 and minus infinity until somebody asks for the density.
        FluidState expected = Water.Source.StateAt(P, 41674073.97, H, 51151.4215);

        Close.AssertAreClose(expected[property], Water.StateAt(P, 41674073.97, H, 51151.4215)[property], 1e-4);
    }

    [TestMethod]
    public void Defect_09_T8_a_fluid_without_conductivity_still_has_a_viscosity()
    {
        // The original refuses the viscosity of saturated krypton, and its Prandtl number is 0.
        GridTableModel krypton = SampleTables.Create("Krypton", 100, 80);

        double viscosity = krypton.StateAt(T, 185.95, Q, 1).Viscosity;

        Close.AssertAreClose(krypton.Source.StateAt(T, 185.95, Q, 1).Viscosity, viscosity, 1e-6);

        // Krypton has a conductivity here, which the original does not know. This fluid still has none.
        GridTableModel butene = SampleTables.Create("R1336mzz(E)", 100, 80);
        PureFluidState expected = Fluid.LoadPure("R1336mzz(E)").StateAt(P, 2e6, T, 320);
        Close.AssertAreClose(expected.Viscosity, butene.StateAt(P, 2e6, T, 320).Viscosity, 1e-3);
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => butene.StateAt(P, 2e6, T, 320)[Property.PrandtlNumber]);
    }

    [TestMethod]
    public void Defect_09_T9_a_fluid_without_tables_still_has_its_constants()
    {
        // The original refuses even the critical temperature: "Temperature [232.5 K] is outside the range".
        GridTableModel stearate = SampleTables.Create("SRK::MethylStearate", 375, 40);

        Assert.AreEqual(775, stearate.Constant(Property.CriticalTemperature), 1e-9);
        Assert.ThrowsException<OutOfRangeException>(() => stearate.StateAt(P, 1e5, T, 400));
    }

    [TestMethod]
    public void Defect_09_T11_a_failed_point_does_not_spoil_the_conductivity_of_the_boiling_liquid()
    {
        // The original: "kV is invalid". Its equation has 0.1506767, ours 0.1503219 because of 04-16.4.
        GridTableModel refrigerant = SampleTables.Create("R22", 100, 80);

        double conductivity = refrigerant.StateAt(P, 530.6131, Q, 0)[Property.ThermalConductivity];

        Close.AssertAreClose(0.1503219, conductivity, 1e-6);
    }

    [TestMethod]
    public void Defect_09_T12_the_saturation_curve_has_a_slope_at_its_beginning()
    {
        // The original: "Invalid index (1) to calc_first_saturation_deriv in TabularBackends".
        GridTableModel refrigerant = SampleTables.Create("R115", 100, 80);

        double slope = refrigerant.StateAt(P, 2208.146535309195, Q, 0).SaturationDerivative(Rho, T);

        Close.AssertAreClose(-20.67813, slope, 1e-6);
    }

    [TestMethod]
    public void Defect_09_T10_a_negative_heat_capacity_is_refused()
    {
        // The original returns -3320.16 J/(mol·K).
        GridTableState state = SampleTables.Create("1-Butene", 100, 80).StateAt(P, 3755734.4639, T, 415.42861215);

        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.MolarIsobaricHeatCapacity]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.SpeedOfSound]);
    }
}
