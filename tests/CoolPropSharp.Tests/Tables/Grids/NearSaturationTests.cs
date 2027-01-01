using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>
/// Beside the saturation curve the cell of a state has points of both phases, so another one stands in for it. It must be the
/// nearest one of the right phase.
/// </summary>
[TestClass]
public sealed class NearSaturationTests
{
    [TestMethod]
    [DataRow(TableInterpolation.Bicubic)]
    [DataRow(TableInterpolation.TaylorSeries)]
    public void A_liquid_uses_the_cell_at_the_next_pressure_if_it_is_nearer_than_that_at_the_next_temperature(
        TableInterpolation method)
    {
        // The cell with the same pressures is more than one step colder. With it, the error would be 0.4 %.
        GridTableModel deuterium = SampleTables.Create("Deuterium", 400, 80).With(method);
        FluidState expected = deuterium.Source.StateAt(P, 925731.6016, T, 34.2390875);

        GridTableState actual = deuterium.StateAt(P, 925731.6016, T, 34.2390875);

        Close.AssertAreClose(expected.MolarDensity, actual.MolarDensity, 1e-5);
    }

    [TestMethod]
    public void A_gas_just_below_the_critical_pressure_may_use_points_above_it()
    {
        // Enthalpy and pressure change evenly across the critical pressure, so there is no reason to extrapolate from below. This
        // is only 0.1 % below it. There the formula alone would be better than the one that is fitted to the curve (0.001 %).
        GridTableModel propane = SampleTables.Create("n-Propane", 100, 60);
        FluidState expected = propane.Source.StateAt(P, 4246423, H, 26419.05);

        Close.AssertAreClose(expected.MolarDensity, propane.StateAt(P, 4246423, H, 26419.05).MolarDensity, 2e-3);
    }

    [TestMethod]
    [DataRow("Acetone", 4587429.924, 506.5759)]
    [DataRow("Cyclopentane", 4582159.159, 511.8469)]
    public void A_gas_next_to_the_critical_point_has_the_density_of_a_gas(string fluid, double pressure, double temperature)
    {
        GridTableModel tables = SampleTables.Create(fluid, 100, 80);

        double density = tables.StateAt(P, pressure, T, temperature).MolarDensity;

        Assert.IsTrue(density < tables.Constant(Property.CriticalMolarDensity) && density > 2000, $"{density} mol/m³");
    }

    [TestMethod]
    [DataRow("R507A", 343.683156)]
    [DataRow("Air", 132.6)]
    public void The_saturation_curve_of_a_blend_reaches_the_critical_point(string fluid, double temperature)
    {
        // The vapour alone ends a little earlier, and the last step of the table before the critical point is half a percent.
        GridTableModel tables = SampleTables.Create(fluid, 100, 80);
        double expected = tables.Source.StateAt(T, temperature, Q, 1).Pressure;

        Close.AssertAreClose(expected, tables.StateAt(T, temperature, Q, 1).Pressure, 1e-3);
    }

    [TestMethod]
    public void A_liquid_never_gets_a_much_higher_density_than_the_colder_points_beside_it()
    {
        // Just below the boiling temperature of 144.376 K. The formula of the colder cell swings to 34429 mol/m³ here.
        GridTableModel fluorine = SampleTables.Create("Fluorine", 100, 80);

        double density = fluorine.StateAt(P, 5230685.34323789, T, 144.33463012906486).MolarDensity;

        Close.AssertAreClose(17985.91, density, 0.2);
    }

    [TestMethod]
    public void A_compressible_liquid_does_not_use_cells_at_higher_pressures_instead_of_colder_ones()
    {
        // Next to the critical point the density changes rapidly with pressure. A cell two steps higher gave 20492 mol/m³.
        GridTableModel carbonDioxide = SampleTables.Create("CarbonDioxide", 246, 80);

        double density = carbonDioxide.StateAt(P, 6919163.3451726455, T, 301.3182169924799).MolarDensity;

        Close.AssertAreClose(14803.76, density, 0.06);
    }

    [TestMethod]
    public void A_boiling_liquid_is_not_found_far_below_the_pressure_at_which_it_boils()
    {
        // It is the saturated liquid at 4.691 MPa. The points of this small table are so far apart that an extrapolated formula
        // gives 3.948 MPa.
        GridTableModel acetone = SampleTables.Create("SRK::Acetone", 375, 80);

        double expected = acetone.Source.StateAt(T, 507.96678112899946, S, 77.3986223209492).Pressure;

        Close.AssertAreClose(expected, acetone.StateAt(T, 507.96678112899946, S, 77.3986223209492).Pressure, 5e-2);
    }

    [TestMethod]
    public void A_gas_is_not_found_at_a_pressure_at_which_it_would_be_liquid()
    {
        // The equation has 958571 Pa. An extrapolated formula of this small table gives 985408 Pa, where D6 is already a liquid.
        GridTableModel siloxane = SampleTables.Create("D6", 100, 80);

        double expected = siloxane.Source.StateAt(T, 645.7222745286066, S, 230.16443193370435).Pressure;

        Close.AssertAreClose(expected, siloxane.StateAt(T, 645.7222745286066, S, 230.16443193370435).Pressure, 1e-2);
    }

    [TestMethod]
    public void A_gas_below_the_critical_temperature_is_not_found_above_the_critical_pressure()
    {
        // It is a gas at 11.333 MPa. An extrapolated formula of this small table gives 11.777 MPa, but the critical pressure is
        // 11.363 MPa.
        GridTableModel ammonia = SampleTables.Create("Ammonia", 100, 80);

        double expected = ammonia.Source.StateAt(T, 405.52009675266794, S, 72.04246762977066).Pressure;

        Close.AssertAreClose(expected, ammonia.StateAt(T, 405.52009675266794, S, 72.04246762977066).Pressure, 1e-2);
    }

    [TestMethod]
    [DataRow("SulfurDioxide", 100, 430.13131698219536, S, 53.796238636216735, 7819458.93)]
    [DataRow("CarbonDioxide", 246, 302.80389979193166, Rho, 7539.069472619615, 7156890.73)]
    public void A_series_is_chosen_that_fits_the_saturated_state_close_to_the_critical_point(
        string fluid, int columns, double temperature, Property other, double value, double expected)
    {
        // The original has 6 % and 4 % less or more, although these small tables contain better values.
        GridTableModel tables = SampleTables.Create(fluid, columns, 80).With(TableInterpolation.TaylorSeries);

        Close.AssertAreClose(expected, tables.StateAt(T, temperature, other, value).Pressure, 5e-3);
    }

    [TestMethod]
    public void A_gas_that_seems_to_be_beyond_the_curve_is_looked_for_on_the_right_side_of_it()
    {
        // The nearest formula has this density at 11.440 MPa, 2 % above the right pressure and above the critical one.
        GridTableModel ammonia = SampleTables.Create("Ammonia", 100, 80).With(TableInterpolation.TaylorSeries);
        const double Temperature = 404.8;
        const double Density = 10734.376;

        double expected = ammonia.Source.StateAt(T, Temperature, Rho, Density).Pressure;

        Close.AssertAreClose(expected, ammonia.StateAt(T, Temperature, Rho, Density).Pressure, 0.012);
    }

    [TestMethod]
    public void A_boiling_liquid_found_from_its_density_has_the_right_enthalpy()
    {
        // The boiling liquid has 27177 J/mol. An extrapolated formula gives 4161 J/mol.
        GridTableModel butene = SampleTables.Create("SRK::trans-2-Butene", 375, 80);

        FluidState expected = butene.Source.StateAt(T, 427.3039945336903, Rho, 3975.47464620054);
        FluidState state = butene.StateAt(T, 427.3039945336903, Rho, 3975.47464620054);

        Close.AssertAreClose(expected.Pressure, state.Pressure, 1e-3);
        Close.AssertAreClose(expected[Property.MolarEnthalpy], state[Property.MolarEnthalpy], 1e-4);
    }

    [TestMethod]
    public void The_entropy_of_a_boiling_liquid_does_not_lead_to_a_trace_of_vapour()
    {
        // The vapour has a pressure of 6e-8 Pa. Rounding of the 16th digit of the entropy made the density 10 % too low.
        GridTableModel palmitate = SampleTables.Create("PR::MethylPalmitate", 375, 80);
        const double Temperature = 226.62708850551437;
        FluidState liquid = palmitate.Source.StateAt(T, Temperature, Q, 0);

        GridTableState actual = palmitate.StateAt(T, Temperature, S, -591.2236264704554);

        Close.AssertAreClose(liquid.MolarDensity, actual.MolarDensity, 1e-6);
    }

    [TestMethod]
    public void A_supercritical_state_in_a_wide_gap_between_two_series_is_found()
    {
        // The equation has 5243191 Pa.
        GridTableModel ethylene = SampleTables.Create("R1132(E)", 100, 80).With(TableInterpolation.TaylorSeries);

        double pressure = ethylene.StateAt(T, 349.7958716519464, Rho, 5200.039833210228).Pressure;

        Close.AssertAreClose(5243190.57, pressure, 0.02);
    }

    [TestMethod]
    public void A_gas_is_not_found_far_below_the_temperature_of_the_saturated_vapour()
    {
        // It is almost saturated at 33.07 K. An extrapolated series has the same density at 23.23 K, where hydrogen is a liquid.
        GridTableModel hydrogen = SampleTables.Create("Hydrogen", 200, 200).With(TableInterpolation.TaylorSeries);

        double expected = hydrogen.Source.StateAt(P, 1282112.7749163376, Rho, 13029.752652667137).Temperature;

        Close.AssertAreClose(expected, hydrogen.StateAt(P, 1282112.7749163376, Rho, 13029.752652667137).Temperature, 1e-3);
    }

    [TestMethod]
    public void A_state_is_not_looked_for_where_the_temperature_would_fall_with_heat()
    {
        // The formula of the state's own place bends back, and has the same density at 38106 J/mol as well.
        GridTableModel isopentane = SampleTables.Create("Isopentane", 200, 200).With(TableInterpolation.TaylorSeries);
        const double Pressure = 3323673.9526671474;
        const double Density = 2470.3315270840535;

        double expected = isopentane.Source.StateAt(P, Pressure, Rho, Density)[H];

        Assert.AreEqual(expected, isopentane.StateAt(P, Pressure, Rho, Density)[H], 50);
    }

    [TestMethod]
    public void An_expansion_coefficient_is_refused_where_the_heat_capacity_is_negative()
    {
        GridTableState state = SampleTables.Create("Ammonia", 100, 80)
            .StateAt(P, 11357615.401377691, H, 20846.72557213179);

        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.MolarIsobaricHeatCapacity]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.IsobaricExpansionCoefficient]);
    }

    [TestMethod]
    public void A_liquid_searched_by_density_has_not_the_enthalpy_of_a_gas()
    {
        // The boiling liquid has 71970 J/mol. A cell above the critical pressure has the same density at 100711 J/mol, too.
        GridTableModel nonane = SampleTables.Create("SRK::n-Nonane", 375, 80);

        GridTableState state = nonane.StateAt(P, 2130559.2570103267, Rho, 1840.9238961044473);

        Assert.IsTrue(state[H] < 75000, $"{state[H]} J/mol");
    }

    [TestMethod]
    public void Points_colder_than_the_range_of_the_equation_are_not_used()
    {
        // Cubic equations give states of isobutane at 104 K, although its range begins at 122 K. With such a point the error of
        // the entropy is 0.37 J/(mol·K), and 0.21 without.
        GridTableModel isobutane = SampleTables.Create("PR::IsoButane", 375, 80).With(TableInterpolation.TaylorSeries);
        const double Pressure = 210285911.7027349;
        const double Enthalpy = 11458.861746576787;

        double expected = isobutane.Source.StateAt(P, Pressure, H, Enthalpy)[S];

        Assert.AreEqual(expected, isobutane.StateAt(P, Pressure, H, Enthalpy)[S], 0.25);
    }

    [TestMethod]
    public void A_negative_compressibility_is_refused()
    {
        GridTableState state = SampleTables.Create("Ammonia", 100, 80)
            .StateAt(P, 11357615.401377691, H, 20846.72557213179);

        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.IsothermalCompressibility]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.SpeedOfSound]);
    }
}
