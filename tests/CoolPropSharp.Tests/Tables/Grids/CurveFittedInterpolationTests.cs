using CoolPropSharp.Tables.Grids;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>
/// Beside the saturation curve the formulas agree with the curve, and at the edge of their own place they are unchanged.
/// </summary>
[TestClass]
public sealed class CurveFittedInterpolationTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property H = Property.MolarEnthalpy;
    private const Property S = Property.MolarEntropy;
    private const Property Rho = Property.MolarDensity;

    private static readonly GridTableModel s_ethanol = SampleTables.Create("Ethanol", 100, 80);

    [TestMethod]
    [DataRow(Phase.Liquid)]
    [DataRow(Phase.Gas)]
    public void A_formula_has_the_values_of_the_saturation_curve_there(Phase side)
    {
        const double Pressure = 5.0e6;
        (CurveFittedInterpolation fitted, IGridInterpolation formulas, GridPoint saturated) = BesideCurve(Pressure, side);
        SaturatedPhaseTable phase = PhaseOn(side);

        double value = fitted.Value(Rho, saturated.Position, saturated.X, Pressure);
        double uncorrected = formulas.Value(Rho, saturated.Position, saturated.X, Pressure);

        Close.AssertAreClose(phase.At(Pressure, Rho), value, 1e-12);
        Assert.AreNotEqual(value, uncorrected, 1e-6 * value);
    }

    [TestMethod]
    [DataRow(Phase.Liquid)]
    [DataRow(Phase.Gas)]
    public void Neither_the_value_nor_the_slope_jumps_at_the_edge_of_a_cell(Phase side)
    {
        const double Pressure = 5.0e6;
        (CurveFittedInterpolation fitted, _, GridPoint saturated) = BesideCurve(Pressure, side);
        GridAxis columns = s_ethanol.Tables.OfEnthalpy.Columns;
        int edge = side == Phase.Liquid ? saturated.Position.Column + 1 : saturated.Position.Column;
        double step = 1e-6 * (columns[1] - columns[0]);

        double before = fitted.Value(T, saturated.Position, columns[edge] - step, Pressure);
        double after = fitted.Value(T, saturated.Position, columns[edge] + step, Pressure);
        double slopeBefore = fitted.Slopes(T, saturated.Position, columns[edge] - step, Pressure).X;
        double slopeAfter = fitted.Slopes(T, saturated.Position, columns[edge] + step, Pressure).X;

        Close.AssertAreClose(before, after, 1e-7);
        Close.AssertAreClose(slopeBefore, slopeAfter, 1e-3);
    }

    [TestMethod]
    [DataRow(Phase.Liquid)]
    [DataRow(Phase.Gas)]
    public void A_corrected_formula_can_be_solved_between_its_cell_and_the_curve(Phase side)
    {
        const double Pressure = 5.0e6;
        (CurveFittedInterpolation fitted, _, GridPoint saturated) = BesideCurve(Pressure, side);
        GridAxis columns = s_ethanol.Tables.OfEnthalpy.Columns;
        int edge = side == Phase.Liquid ? saturated.Position.Column + 1 : saturated.Position.Column;
        double x = (columns[edge] + saturated.X) / 2;

        double[] solutions = fitted.SolveForX(Rho, fitted.Value(Rho, saturated.Position, x, Pressure), saturated.Position, Pressure);

        Close.AssertAreClose(x, solutions.MinBy(solution => Math.Abs(solution - x)), 1e-9);
    }

    [TestMethod]
    public void A_state_in_a_frozen_hole_is_not_spoiled_by_the_curve_on_the_other_side()
    {
        // The cell to the right of cold water ends only two columns before the boiling curve.
        GridTableModel water = SampleTables.Create("Water", 100, 80);
        double expected = water.Source.StateAt(P, 35039.5, T, 276.709)[H];
        UniformTable table = water.Tables.OfEnthalpy;
        var formulas = new BicubicInterpolation(table);
        var fitted = new CurveFittedInterpolation(table, formulas, water.Tables.Saturation);
        var cell = new GridPosition(1, table.Rows.IntervalOf(35039.5));

        Assert.IsTrue(expected < table.Columns[1]);
        Close.AssertAreClose(276.709, fitted.Value(T, cell, expected, 35039.5), 1e-4);
    }

    [TestMethod]
    [DataRow(P, 6201453.0, 512.0)]
    [DataRow(T, 6201453.0, 512.0)]
    public void The_state_does_not_depend_on_the_property_from_which_it_is_found(Property known, double pressure, double temperature)
    {
        FluidState source = s_ethanol.Source.StateAt(P, pressure, T, temperature);

        double fromDensity = s_ethanol.StateAt(known, source[known], Rho, source[Rho])[H];
        double fromEntropy = s_ethanol.StateAt(known, source[known], S, source[S])[H];

        Close.AssertAreClose(source[H], fromDensity, 5e-3);
        Close.AssertAreClose(source[H], fromEntropy, 5e-3);
    }

    [TestMethod]
    [DataRow(TableInterpolation.Bicubic, "DimethylEther", 100, P, 2.93525599085837, Rho, 19148.95677619874)]
    [DataRow(TableInterpolation.Bicubic, "SRK::n-Octane", 375, P, 23027.539616720445, Rho, 4958.4456379823105)]
    [DataRow(TableInterpolation.TaylorSeries, "R141b", 100, P, 1700.7125840007232, H, 17081.854119634172)]
    [DataRow(TableInterpolation.TaylorSeries, "PR::DimethylEther", 375, T, 121.19783354470326, Rho, 19266.205393873348)]
    public void The_change_of_a_cold_liquid_with_pressure_is_that_of_the_plain_formula(
        TableInterpolation method, string fluid, int columns, Property known, double value, Property other, double otherValue)
    {
        // These liquids are about to boil. The rounding of the saturation curve is larger than what the pressure changes.
        GridTableModel table = SampleTables.Create(fluid, columns, 80).With(method);

        FluidState expected = table.Source.StateAt(known, value, other, otherValue);
        FluidState actual = table.StateAt(known, value, other, otherValue);

        foreach (Property property in (Property[])
            [Property.IsothermalCompressibility, Property.SpeedOfSound, Property.MolarIsochoricHeatCapacity])
        {
            Close.AssertAreClose(expected[property], actual[property], 5e-3);
        }
    }

    [TestMethod]
    public void A_compressed_liquid_beside_the_way_to_the_curve_is_corrected_less_than_the_curve()
    {
        // The state is above the critical pressure, the curve at the same temperature below it. There the density changes much faster.
        GridTableModel propane = SampleTables.Create("n-Propane", 200, 200);
        FluidState expected = propane.Source.StateAt(T, 369.14396223743415, Rho, 7026.116790813639);

        double actual = propane.StateAt(T, expected.Temperature, Rho, expected[Rho]).Pressure;

        Close.AssertAreClose(expected.Pressure, actual, 4e-2);
    }

    [TestMethod]
    public void A_gas_is_found_although_the_place_of_its_formula_ends_just_beyond_the_curve()
    {
        // The formula has this density 0.02 steps outside its place. The correction must not begin with a jump there.
        GridTableModel propane = SampleTables.Create("n-Propane", 100, 80).With(TableInterpolation.TaylorSeries);
        FluidState expected = propane.Source.StateAt(T, 352.78567699172527, Rho, 1866.6466766814012);

        double actual = propane.StateAt(T, expected.Temperature, Rho, expected[Rho]).Pressure;

        Close.AssertAreClose(expected.Pressure, actual, 2.5e-2);
    }

    [TestMethod]
    public void A_gas_of_almost_no_pressure_is_not_compared_with_the_inaccurate_curve_there()
    {
        GridTableModel table = SampleTables.Create("MethylLinoleate", 100, 80);
        FluidState expected = table.Source.StateAt(P, 2.066242751771398e-6, H, -152443.91994038777);

        double actual = table.StateAt(P, expected.Pressure, H, expected[H])[Rho];

        Close.AssertAreClose(expected[Rho], actual, 2e-3);
    }

    [TestMethod]
    [DataRow(TableInterpolation.TaylorSeries, "Argon", 0.2)]
    [DataRow(TableInterpolation.Bicubic, "Argon", 0.1)]
    [DataRow(TableInterpolation.TaylorSeries, "CarbonDioxide", 0.1)]
    public void The_heat_capacity_has_no_peaks_along_the_dew_curve(TableInterpolation method, string fluid, double tolerance)
    {
        // Where the curve lies just outside the place of a formula, the correction has only a very short way for its whole effect. Without
        // a correction, the heat capacity of argon is 15 % too low here.
        GridTableModel table = SampleTables.Create(fluid, 100, 80).With(method);
        double critical = table.Source.Constant(Property.CriticalTemperature);

        for (double temperature = 0.75 * critical; temperature < 0.9 * critical; temperature += 5e-4 * critical)
        {
            double pressure = 0.9995 * table.Source.StateAt(T, temperature, Property.MolarQuality, 1).Pressure;
            double expected = table.Source.StateAt(T, temperature, P, pressure)[Property.MolarIsobaricHeatCapacity];
            double actual = table.StateAt(T, temperature, P, pressure)[Property.MolarIsobaricHeatCapacity];

            Close.AssertAreClose(expected, actual, tolerance);
        }
    }

    [TestMethod]
    [DataRow(TableInterpolation.TaylorSeries, "CarbonDioxide", 3971777.7629811633, 20786.279566373694)]
    public void The_speed_of_sound_of_a_liquid_comes_from_the_nearest_formula(
        TableInterpolation method, string fluid, double pressure, double density)
    {
        GridTableModel table = SampleTables.Create(fluid, 100, 80).With(method);

        double expected = table.Source.StateAt(P, pressure, Rho, density)[Property.SpeedOfSound];
        double actual = table.StateAt(P, pressure, Rho, density)[Property.SpeedOfSound];

        Close.AssertAreClose(expected, actual, 2e-2);
    }

    [TestMethod]
    [DataRow(T, 300.0, 562257.0, Phase.Liquid)]
    [DataRow(P, 329.877, 1710818.0, Phase.Gas)]
    public void A_superheated_liquid_or_supercooled_gas_is_found_several_steps_beyond_the_curve(
        Property known, double temperature, double pressure, Phase phase)
    {
        GridTableModel table = SampleTables.Create("R134a", 200, 200);
        FluidState expected = table.Source.StateAt(T, temperature, P, pressure, phase);

        FluidState actual = table.StateAt(known, expected[known], Rho, expected[Rho], phase);

        Close.AssertAreClose(expected.Temperature, actual.Temperature, 1e-3);
        Close.AssertAreClose(expected.Pressure, actual.Pressure, 1e-3);
    }

    [TestMethod]
    [DataRow(TableInterpolation.TaylorSeries, "Nitrogen", 128.98152704088884, 4591.551530491062)]
    [DataRow(TableInterpolation.TaylorSeries, "Nitrogen", 128.7431488755466, 4476.958730101967)]
    [DataRow(TableInterpolation.Bicubic, "PR::n-Hexane", 507.98704584808127, 1384.785578990583)]
    [DataRow(TableInterpolation.Bicubic, "SRK::n-Octane", 569.507276086467, 960.0629978373227)]
    public void A_gas_above_the_critical_temperature_keeps_the_density_from_which_it_is_found(
        TableInterpolation method, string fluid, double temperature, double density)
    {
        GridTableModel table = SampleTables.Create(fluid, 100, 80).With(method);

        FluidState actual = table.StateAt(T, temperature, Rho, density);

        Close.AssertAreClose(density, actual[Rho], 1e-9);
    }

    [TestMethod]
    public void A_gas_just_above_the_critical_temperature_is_not_corrected_too_much()
    {
        GridTableModel table = SampleTables.Create("Nitrogen", 200, 200);
        double expected = table.Source.StateAt(P, 3.2e6, T, 130)[Rho];

        double actual = table.StateAt(P, 3.2e6, T, 130)[Rho];

        Close.AssertAreClose(expected, actual, 3e-2);
    }

    [TestMethod]
    [DataRow(TableInterpolation.Bicubic)]
    [DataRow(TableInterpolation.TaylorSeries)]
    public void A_gas_at_the_lowest_pressure_of_the_curve_has_all_its_properties(TableInterpolation method)
    {
        GridTableModel table = SampleTables.Create("Water", 200, 200).With(method);
        FluidState expected = table.Source.StateAt(P, table.Tables.OfTemperature.Rows.Minimum, T, 280);

        FluidState fromPressure = table.StateAt(P, expected.Pressure, T, 280);
        FluidState fromDensity = table.StateAt(T, 280, Rho, expected[Rho]);

        Close.AssertAreClose(expected[Property.IsothermalCompressibility], fromPressure[Property.IsothermalCompressibility], 1e-3);
        Close.AssertAreClose(expected[Property.SpeedOfSound], fromPressure[Property.SpeedOfSound], 1e-3);
        Close.AssertAreClose(expected.Pressure, fromDensity.Pressure, 1e-2);
    }

    [TestMethod]
    public void Every_corrected_formula_can_be_solved_where_the_enthalpy_is_negative()
    {
        const double Pressure = 1.0e4;
        (CurveFittedInterpolation fitted, _, GridPoint saturated) = BesideCurve(Pressure, Phase.Liquid);
        double edge = s_ethanol.Tables.OfEnthalpy.Columns[saturated.Position.Column + 1];
        Assert.IsTrue(edge < 0);

        for (double way = 0.05; way < 1; way += 0.05)
        {
            double x = edge + way * (saturated.X - edge);
            double[] solutions = fitted.SolveForX(
                Rho, fitted.Value(Rho, saturated.Position, x, Pressure), saturated.Position, Pressure);

            Assert.IsTrue(Array.Exists(solutions, solution => Math.Abs(solution - x) < 1e-9 * Math.Abs(x)), $"No root at {x}.");
        }
    }

    /// <summary>Returns the formulas of the table of enthalpy, and the saturated state with the cell that stands in for its own.</summary>
    private static (CurveFittedInterpolation Fitted, IGridInterpolation Formulas, GridPoint Saturated) BesideCurve(
        double pressure, Phase side)
    {
        UniformTable table = s_ethanol.Tables.OfEnthalpy;
        var formulas = new BicubicInterpolation(table);
        var fitted = new CurveFittedInterpolation(table, formulas, s_ethanol.Tables.Saturation);
        GridPoint? saturated = new PositionChoice(table, fitted).At(
            PhaseOn(side).At(pressure, H), pressure, side == Phase.Liquid ? FluidSide.Liquid : FluidSide.Gas);
        return (fitted, formulas, saturated ?? throw new InvalidOperationException("The table has no cell beside the curve."));
    }

    private static SaturatedPhaseTable PhaseOn(Phase side) =>
        side == Phase.Liquid ? s_ethanol.Tables.Saturation.Liquid : s_ethanol.Tables.Saturation.Vapour;
}
