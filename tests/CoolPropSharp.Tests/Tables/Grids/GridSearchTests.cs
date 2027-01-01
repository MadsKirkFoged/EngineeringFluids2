using CoolPropSharp.Tables.Grids;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>The search along a row or column ends in the right place, or refuses. The equations tell what is right.</summary>
[TestClass]
public sealed class GridSearchTests
{
    [TestMethod]
    [DataRow("CarbonDioxide", 320.79566498133937, 6352.491976569258)]
    [DataRow("PR::n-Propane", 395.90909635526157, 2571.2261760812103)]
    [DataRow("Water", 659.6054318381991, 9735.35086021961)]
    [DataRow("CarbonDioxide", 319.39959720233145, 5208.6811014816985)]
    public void The_nearest_series_is_not_taken_if_the_neighbouring_columns_contradict_it(
        string fluid, double temperature, double density)
    {
        // The first two: a series has this density in its own place, too, but one or two rows away, and the pressure would be 5 % and
        // 15 % too high. The others: the state is in a gap between two series, and the nearer one would be wrong by 4 % and 1.6 %.
        GridTableModel tables = SampleTables.Create(fluid, 200, 200).With(TableInterpolation.TaylorSeries);

        double expected = tables.Source.StateAt(T, temperature, Rho, density).Pressure;

        Close.AssertAreClose(expected, tables.StateAt(T, temperature, Rho, density).Pressure, 0.01);
    }

    /// <summary>
    /// The rows are a factor of 1.5 apart in density here, in the middle of a jump from 1249 to 6143 mol/m³. The series of the next
    /// column has the state, but far beside its own place. The others would be wrong by 16 % and 18 %.
    /// </summary>
    [TestMethod]
    [DataRow(Rho, 3328.090245771619)]
    [DataRow(S, 77.25886245960733)]
    public void A_series_that_agrees_with_the_estimate_is_better_than_one_with_the_state_near_its_place(Property known, double value)
    {
        GridTableModel butene = SampleTables.Create("1-Butene", 100, 80).With(TableInterpolation.TaylorSeries);

        double expected = butene.Source.StateAt(T, 419.97264923016195, known, value).Pressure;

        Close.AssertAreClose(expected, butene.StateAt(T, 419.97264923016195, known, value).Pressure, 1e-3);
    }

    /// <summary>
    /// Next to the critical point, the density changes by a multiple from one row to the next. The search doubts a formula that is a
    /// quarter of a step away from the estimate, so the estimate itself has to be better than that.
    /// </summary>
    [TestMethod]
    [DataRow("1-Butene", 420.5, 3000)]
    [DataRow("CarbonDioxide", 306, 8000)]
    [DataRow("R32", 352.5, 9500)]
    public void The_estimate_is_good_next_to_the_critical_point(string fluid, double temperature, double density)
    {
        const double WidthOfGap = 0.25;
        GridTableModel tables = SampleTables.Create(fluid, 100, 80);
        FluidState state = tables.Source.StateAt(T, temperature, Rho, density);

        double place = tables.Tables.OfTemperature.Rows.PlaceOf(state.Pressure);

        Assert.AreEqual(place, EstimatedPlace(tables, state, Rho).Place, WidthOfGap);
        Assert.AreEqual(place, EstimatedPlace(tables, state, S).Place, WidthOfGap);
    }

    /// <summary>
    /// The heat capacity of these large molecules is 80 to 154 times the gas constant. So the pressure rises with a high power of the
    /// temperature if the entropy stays the same, and a straight line between two columns is far from it.
    /// </summary>
    [TestMethod]
    [DataRow("PR::MethylOleate", 3872.418, 2112.4648)]
    [DataRow("PR::n-Dodecane", 1147.248, 552.0542)]
    [DataRow("PR::MD3M", 1527.6307, 1170.14442)]
    public void A_hot_gas_is_found_from_entropy_as_exactly_as_the_table_allows(string fluid, double temperature, double entropy)
    {
        // With a straight line, the search took a series that was far from its place. The pressure was wrong by 1.6 %, 0.4 % and 3.6 %.
        GridTableModel tables = SampleTables.Create(fluid, 375, 80).With(TableInterpolation.TaylorSeries);
        FluidState expected = tables.Source.StateAt(T, temperature, S, entropy);

        double place = tables.Tables.OfTemperature.Rows.PlaceOf(expected.Pressure);

        Assert.AreEqual(place, EstimatedPlace(tables, expected, S).Place, 0.02);
        Close.AssertAreClose(expected.Pressure, tables.StateAt(T, temperature, S, entropy).Pressure, 1.5e-3);
    }

    [TestMethod]
    [DataRow("Hydrogen", 33.550153043201185, 14.041787939097073, 0.12)]
    [DataRow("Neon", 44.41611834420622, 23.357149349382674, 0.03)]
    [DataRow("Deuterium", 38.60846341945794, 15.815634728624413, 0.015)]
    public void A_liquid_with_constant_entropy_is_not_followed_from_far_below_the_critical_temperature(
        string fluid, double temperature, double entropy, double largestError)
    {
        // The colder column of hydrogen is at 0.87 Tc, where this entropy is that of a boiling fluid. With it, the pressure would be
        // 37 % too high instead of 10 %. The columns are too far apart for a better result. The others would be wrong by 15 % to 17 %.
        GridTableModel tables = SampleTables.Create(fluid, 200, 200);

        double expected = tables.Source.StateAt(T, temperature, S, entropy).Pressure;

        Close.AssertAreClose(expected, tables.StateAt(T, temperature, S, entropy).Pressure, largestError);
    }

    [TestMethod]
    [DataRow("Deuterium", 38.778959761208704, 29.289306245565445)]
    [DataRow("Hydrogen", 33.753438987550325, 26.192403372083202)]
    public void A_gas_with_constant_entropy_is_followed_even_from_far_below_the_critical_temperature(
        string fluid, double temperature, double entropy)
    {
        // The formulas alone would be wrong by 23 % and 15 %.
        GridTableModel tables = SampleTables.Create(fluid, 200, 200);

        double expected = tables.Source.StateAt(T, temperature, S, entropy).Pressure;

        Close.AssertAreClose(expected, tables.StateAt(T, temperature, S, entropy).Pressure, 0.05);
    }

    [TestMethod]
    public void A_gas_found_from_entropy_has_an_enthalpy_that_fits_the_saturated_vapour()
    {
        // An extrapolated formula has this entropy at a density of 2160 mol/m³, and its enthalpy is wrong by 4000 J/mol.
        GridTableModel ethanol = SampleTables.Create("Ethanol", 100, 80);

        FluidState expected = ethanol.Source.StateAt(T, 512.5194669682886, S, 88.14797182884934);
        FluidState state = ethanol.StateAt(T, 512.5194669682886, S, 88.14797182884934);

        Close.AssertAreClose(expected.MolarDensity, state.MolarDensity, 1e-2);
        Close.AssertAreClose(expected[Property.MolarEnthalpy], state[Property.MolarEnthalpy], 1e-3);
    }

    [TestMethod]
    public void The_own_series_is_taken_if_the_neighbouring_rows_are_too_far_apart_to_contradict_it()
    {
        // The two rows beside this pressure have the density 76 columns apart. The estimate between them is wrong by 3 columns.
        const double Pressure = 199769172.00727788;
        const double Density = 5329.082312310877;
        GridTableModel tables = SampleTables.Create("PR::R134a", 375, 80).With(TableInterpolation.TaylorSeries);

        double expected = tables.Source.StateAt(P, Pressure, Rho, Density).Temperature;

        Close.AssertAreClose(expected, tables.StateAt(P, Pressure, Rho, Density).Temperature, 1e-3);
    }

    [TestMethod]
    public void The_place_on_a_line_of_constant_density_is_estimated_from_the_columns_beside_it()
    {
        // An ideal gas: the pressure is proportional to the temperature.
        GridAxis pressures = GridAxis.Logarithmic(1e5, 1e6, 100);
        const double Density = 100;
        double PressureAt(double temperature) => Density * 8.314 * temperature;
        double DensityAt(int row, double temperature) => pressures[row] / (8.314 * temperature);

        ExpectedPlace? expected = IsolineEstimate.PlaceOf(
            pressures, Density, 0.25, row => DensityAt(row, 300), row => DensityAt(row, 340));

        Assert.AreEqual(pressures.PlaceOf(PressureAt(310)), expected!.Value.Place, 1e-9);
    }

    [TestMethod]
    public void There_is_no_estimate_if_one_of_the_columns_does_not_have_the_value()
    {
        GridAxis axis = GridAxis.Linear(0, 10, 11);

        Assert.IsNull(IsolineEstimate.PlaceOf(axis, 5.5, 0.5, i => i, i => i + 20));
        Assert.IsNull(IsolineEstimate.PlaceOf(axis, 5.5, 0.5, i => i, _ => double.NaN));
    }

    [TestMethod]
    [DataRow(TableInterpolation.Bicubic)]
    [DataRow(TableInterpolation.TaylorSeries)]
    public void A_cold_liquid_that_is_a_little_thinner_than_the_boiling_one_in_the_table_does_not_boil(TableInterpolation method)
    {
        // The vapour pressure is 3e-8 Pa. A trace of such a vapour would explain the density as well, but not the derivatives.
        GridTableModel glycol = SampleTables.Create("PropyleneGlycol", 100, 80).With(method);
        const double Temperature = 219.19133291847575;
        const double Density = 14349.549487067736;
        double expected = glycol.Source.StateAt(T, Temperature, Rho, Density).PartialDerivative(Rho, H, P);

        GridTableState state = glycol.StateAt(T, Temperature, Rho, Density);

        Assert.AreEqual(Phase.Liquid, state.Phase);
        Close.AssertAreClose(expected, state.PartialDerivative(Rho, H, P), 1e-3);
    }

    [TestMethod]
    public void A_boiling_liquid_is_found_where_the_grid_has_no_points_for_it()
    {
        // The first column of the grid is frozen, and at the second one carbon dioxide boils at a much higher pressure.
        GridTableModel carbonDioxide = SampleTables.Create("CarbonDioxide", 200, 200);

        GridTableState state = carbonDioxide.StateAt(T, 219.46979689055928, S, 24.071846133086936);

        Close.AssertAreClose(585912.862, state.Pressure, 1e-8);
        Close.AssertAreClose(26541.1441, state.MolarDensity, 1e-8);
    }

    [TestMethod]
    [DataRow("S", 6.989837923462113)]
    [DataRow("H", 179.9383524747467)]
    public void A_cold_liquid_is_found_in_the_table_of_temperature_if_that_of_enthalpy_has_no_points(string property, double value)
    {
        // All liquid hydrogen lies in less than three columns of the table of enthalpy.
        GridTableModel hydrogen = SampleTables.Create("Hydrogen", 200, 200);

        GridTableState state = hydrogen.StateAt(P, 509002.92924761394, property == "S" ? S : H, value);

        Close.AssertAreClose(27.339435676054794, state.Temperature, 0.01);
        Close.AssertAreClose(30091.969951028263, state.MolarDensity, 0.01);
    }

    [TestMethod]
    public void A_gas_that_is_hotter_than_the_table_of_enthalpy_is_found_in_that_of_temperature()
    {
        // The heat capacity of this equation becomes negative far above 4054 K, the highest temperature. The enthalpy where the
        // table ends belongs to 1160 K as well, and the columns end there.
        GridTableModel ammonia = SampleTables.Create("SRK::Ammonia", 200, 200);
        FluidState expected = ammonia.Source.StateAt(P, 1e6, T, 2000);
        Assert.IsTrue(expected[H] > ammonia.Tables.OfEnthalpy.Columns.Maximum);

        foreach (Property other in new[] { Rho, H, S, U })
        {
            Close.AssertAreClose(2000, ammonia.StateAt(P, 1e6, other, expected[other]).Temperature, 1e-6);
        }
    }

    [TestMethod]
    public void A_gas_that_is_hotter_than_all_tables_is_refused_with_the_right_reason()
    {
        GridTableModel ammonia = SampleTables.Create("SRK::Ammonia", 200, 200);

        var refusal = Assert.ThrowsException<OutOfRangeException>(() => ammonia.StateAt(P, 1e6, Rho, 0.01));

        StringAssert.Contains(refusal.Message, "hotter than all states in the tables");
    }

    [TestMethod]
    [DataRow("Methane", 200, 200, TableInterpolation.Bicubic, 190.01627890577691, 7611.255835837011)]
    [DataRow("Ammonia", 100, 80, TableInterpolation.TaylorSeries, 405.020605173297, 11081.51750311717)]
    public void A_gas_below_the_critical_temperature_is_never_above_the_critical_pressure(
        string fluid, int columns, int rows, TableInterpolation method, double temperature, double density)
    {
        // Every extrapolated formula has this density at 1 % or 2 % more than the vapour pressure, and that is impossible here.
        GridTableModel tables = SampleTables.Create(fluid, columns, rows).With(method);

        double pressure = tables.StateAt(T, temperature, Rho, density).Pressure;

        Assert.IsTrue(pressure < tables.Source.Constant(Property.CriticalPressure));
        Close.AssertAreClose(tables.Source.StateAt(T, temperature, Rho, density).Pressure, pressure, 3e-3);
    }

    [TestMethod]
    public void A_gas_is_not_refused_because_its_enthalpy_changes_fast_next_to_the_critical_point()
    {
        // 7 % below the pressure of the saturated vapour, but 1.4 R·Tc above its enthalpy. The formula of the next column has the
        // same density at 22.24 MPa, above the critical pressure.
        GridTableModel water = SampleTables.UsualWater(TableInterpolation.Bicubic);

        double pressure = water.StateAt(T, 646.5591535928758, Rho, 7809.723490919612).Pressure;

        Close.AssertAreClose(20291460.48, pressure, 2e-3);
    }

    /// <summary>Where a state should lie in its column, as the two columns beside it tell.</summary>
    private static ExpectedPlace EstimatedPlace(GridTableModel tables, FluidState state, Property known)
    {
        UniformTable table = tables.Tables.OfTemperature;
        double slope = tables.Source.StateAt(T, 0.998 * table.Limits.CriticalTemperature, Property.MolarQuality, 0)
            .SaturationDerivative(P, T);
        int left = table.Columns.IntervalOf(state.Temperature);
        double fraction = (state.Temperature - table.Columns[left]) / (table.Columns[left + 1] - table.Columns[left]);
        return new IsolineEstimate(table, slope).BetweenColumns(known, state[known], left, fraction)!.Value;
    }
}
