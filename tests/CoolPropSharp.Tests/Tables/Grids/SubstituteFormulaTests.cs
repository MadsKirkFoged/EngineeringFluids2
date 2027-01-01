using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>
/// Beside the saturation curve several formulas can stand in for the missing one. These states show why the choice matters: another
/// choice, which seems just as good, had clearly larger errors.
/// </summary>
[TestClass]
public sealed class SubstituteFormulaTests
{
    [TestMethod]
    public void A_gas_uses_a_formula_of_another_enthalpy_rather_than_one_of_another_pressure()
    {
        // With the next pressure, the temperature is 365.874 K instead of 365.238 K.
        GridTableModel isohexane = SampleTables.Create("Isohexane", 100, 80);

        double temperature = isohexane.StateAt(P, 252705.10783476895, S, 89.92173590338398).Temperature;

        Assert.AreEqual(365.238, temperature, 0.01);
    }

    [TestMethod]
    public void A_cold_liquid_uses_the_series_of_the_nearest_enthalpy_even_if_its_pressure_is_much_higher()
    {
        // The two points of the grid are 49 K apart. With the farther one, the error of the entropy is 1.07 J/(mol·K).
        GridTableModel isobutane = SampleTables.Create("PR::IsoButane", 375, 80).With(TableInterpolation.TaylorSeries);
        double expected = isobutane.Source.StateAt(P, 147.74017113355904, Q, 0)[S];

        Assert.AreEqual(expected, isobutane.StateAt(P, 147.74017113355904, H, -498.88)[S], 0.02);
    }

    [TestMethod]
    public void A_search_for_a_boiling_liquid_ends_at_the_nearest_solution()
    {
        // Another cell, in which the pressure fits better, gives 19343 J/mol.
        GridTableModel xylene = SampleTables.Create("PR::p-Xylene", 375, 80).With(TableInterpolation.TaylorSeries);
        double expected = xylene.Source.StateAt(P, 1442.8325240863844, Rho, 0.5761061791015564)[H];

        Assert.AreEqual(expected, xylene.StateAt(P, 1442.8325240863844, Rho, 0.5761061791015564)[H], 50);
    }

    [TestMethod]
    public void The_viscosity_of_a_cold_liquid_comes_from_its_own_temperature()
    {
        // The liquid has points in its own column only at higher pressures. The next warmer cell gives an error of 10 %.
        GridTableModel air = SampleTables.Create("Air", 400, 80);

        double viscosity = air.StateAt(P, 6451.989512018471, T, 60.018426768441884).Viscosity;

        Close.AssertAreClose(3.71582511e-4, viscosity, 0.02);
    }

    /// <summary>
    /// At this temperature the tables have boiling liquid, but no vapour: they begin at a pressure that the vapour has only at a higher
    /// temperature. Without the phase, the viscosity was a mean of a liquid and a gas, 2.714e-4 Pa·s, or the liquid was refused.
    /// </summary>
    [TestMethod]
    [DataRow(TableInterpolation.Bicubic)]
    [DataRow(TableInterpolation.TaylorSeries)]
    public void A_blend_colder_than_the_first_vapour_of_the_table_is_still_a_liquid(TableInterpolation method)
    {
        const double Temperature = 61.83333602828867;
        GridTableModel air = SampleTables.Create("Air", 400, 80).With(method);
        FluidState expected = air.Source.StateAt(Rho, 32768.86983484928, T, Temperature);

        GridTableState state = air.StateAt(Rho, 32768.86983484928, T, Temperature);

        Close.AssertAreClose(expected.Viscosity, state.Viscosity, 0.02);
        Close.AssertAreClose(expected.ThermalConductivity, state.ThermalConductivity, 1e-3);
        Close.AssertAreClose(expected[H], state[H], 1e-3);
    }

    [TestMethod]
    public void The_viscosity_of_liquid_hydrogen_is_not_guessed_from_much_warmer_points()
    {
        // The points begin at 22.6 K. A straight line through them gives 1.42e-5 Pa·s at 14 K, but it is 2.49e-5 Pa·s.
        GridTableModel hydrogen = SampleTables.Create("Hydrogen", 400, 80).With(TableInterpolation.TaylorSeries);
        GridTableState state = hydrogen.StateAt(P, 212155.12505472833, S, -5.912653087221687);

        Assert.ThrowsException<PropertyNotAvailableException>(() => state.Viscosity);
    }

    [TestMethod]
    public void A_gas_beside_the_saturated_vapour_is_not_found_among_colder_liquids()
    {
        // An extrapolated series has this density at 193.6 K, where dodecane is a liquid.
        GridTableModel dodecane = SampleTables.Create("PR::n-Dodecane", 375, 80).With(TableInterpolation.TaylorSeries);

        double expected = dodecane.Source.StateAt(P, 8.060042027741201E-05, Rho, 4.809083510171441E-08).Temperature;

        Close.AssertAreClose(expected, dodecane.StateAt(P, 8.060042027741201E-05, Rho, 4.809083510171441E-08).Temperature, 6e-3);
    }
}
