using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>States with one phase, compared with those of the equations that the tables come from.</summary>
[TestClass]
public sealed class GridTableModelTests
{
    [TestMethod]
    [DataRow(TableInterpolation.Bicubic, 1e-5)]
    [DataRow(TableInterpolation.TaylorSeries, 1e-4)]
    public void The_tables_agree_with_the_equations(TableInterpolation method, double tolerance)
    {
        GridTableModel water = SampleTables.Water(method);
        foreach ((double temperature, double pressure) in new[] { (300, 1e6), (450, 1e5), (800, 5e7), (1500, 1e3) })
        {
            FluidState expected = water.Source.StateAt(T, temperature, P, pressure);

            GridTableState fromTemperature = water.StateAt(T, temperature, P, pressure);
            GridTableState fromEnthalpy = water.StateAt(P, pressure, H, expected[H]);

            foreach (GridTableState state in new[] { fromTemperature, fromEnthalpy })
            {
                string where = $"{temperature} K, {pressure} Pa";
                Close.AssertAreClose(expected.MolarDensity, state.MolarDensity, tolerance, where);
                Close.AssertAreClose(expected.Temperature, state.Temperature, tolerance, where);
                Close.AssertAreClose(expected[H], state[H], tolerance, where);
                Close.AssertAreClose(expected[S], state[S], tolerance, where);
                Close.AssertAreClose(expected[U], state[U], tolerance, where);
                Assert.AreEqual(expected.Phase, state.Phase, where);
                Assert.IsNull(state.VapourQuality);
            }
        }
    }

    [TestMethod]
    [DataRow(Property.MolarIsobaricHeatCapacity)]
    [DataRow(Property.MolarIsochoricHeatCapacity)]
    [DataRow(Property.MassIsobaricHeatCapacity)]
    [DataRow(Property.SpeedOfSound)]
    [DataRow(Property.IsothermalCompressibility)]
    [DataRow(Property.IsobaricExpansionCoefficient)]
    [DataRow(Property.IsentropicExpansionCoefficient)]
    [DataRow(Property.Viscosity)]
    [DataRow(Property.ThermalConductivity)]
    [DataRow(Property.PrandtlNumber)]
    [DataRow(Property.IdealGasMolarIsobaricHeatCapacity)]
    [DataRow(Property.CriticalPressure)]
    public void Every_property_of_a_gas_is_close_to_that_of_the_equations(Property property)
    {
        FluidState expected = SampleTables.Propane(TableInterpolation.Bicubic).Source.StateAt(T, 400, P, 1e6);
        foreach (TableInterpolation method in Enum.GetValues<TableInterpolation>())
        {
            GridTableState state = SampleTables.Propane(method).StateAt(P, 1e6, H, expected[H]);

            Close.AssertAreClose(expected[property], state[property], 5e-3, method.ToString());
        }
    }

    [TestMethod]
    [DataRow(P, H)]
    [DataRow(P, S)]
    [DataRow(P, U)]
    [DataRow(P, Rho)]
    [DataRow(T, Rho)]
    [DataRow(T, S)]
    public void Every_pair_of_inputs_leads_back_to_the_same_state(Property first, Property second)
    {
        // A bicubic polynomial is solved exactly, so the state must have the properties from which it was calculated.
        GridTableModel propane = SampleTables.Propane(TableInterpolation.Bicubic);
        (double, double)[] places = [(250, 2e6), (300, 1e5), (380, 4e6), (450, 5e7), (150, 1e6), (369, 6e6)];
        foreach ((double temperature, double pressure) in places)
        {
            FluidState source = propane.Source.StateAt(T, temperature, P, pressure);

            GridTableState state = propane.StateAt(first, source[first], second, source[second]);

            string where = $"{temperature} K, {pressure} Pa";
            Close.AssertAreClose(source[first], state[first], 1e-11, where);
            Close.AssertAreClose(source[second], state[second], 1e-9, where);
            Close.AssertAreClose(temperature, state.Temperature, 1e-3, where);
        }
    }

    [TestMethod]
    [DataRow(TableInterpolation.Bicubic)]
    [DataRow(TableInterpolation.TaylorSeries)]
    public void All_pairs_find_states_close_to_the_saturation_curve(TableInterpolation method)
    {
        GridTableModel water = SampleTables.UsualWater(method);
        foreach (double pressure in new[] { 2e3, 1e5, 3e6 })
        {
            double boiling = water.Source.StateAt(P, pressure, Q, 0).Temperature;
            foreach (double distance in new[] { -5, -0.1, 0.1, 5 })
            {
                FluidState expected = water.Source.StateAt(T, boiling + distance, P, pressure);
                foreach (Property known in new[] { T, H, S, U, Rho })
                {
                    GridTableState state = water.StateAt(P, pressure, known, expected[known]);

                    string where = $"{known}, {pressure} Pa, {distance} K beside saturation";
                    Close.AssertAreClose(expected.MolarDensity, state.MolarDensity, 2e-2, where);
                    Close.AssertAreClose(expected.Temperature, state.Temperature, 2e-2, where);
                }

                GridTableState fromDensity = water.StateAt(T, expected.Temperature, Rho, expected.MolarDensity);
                GridTableState fromEntropy = water.StateAt(T, expected.Temperature, S, expected[S]);

                Close.AssertAreClose(expected[S], fromDensity[S], 2e-2);
                Close.AssertAreClose(expected.MolarDensity, fromEntropy.MolarDensity, 5e-2);
            }
        }
    }

    [TestMethod]
    public void Mass_and_molar_inputs_give_the_same_state()
    {
        GridTableModel water = SampleTables.Water(TableInterpolation.Bicubic);
        GridTableState molar = water.StateAt(P, 1e6, H, 50_000);

        GridTableState mass = water.StateAt(Property.MassEnthalpy, 50_000 / water.MolarMass, P, 1e6);

        Close.AssertAreClose(molar.Temperature, mass.Temperature, 1e-14);
        Close.AssertAreClose(molar.MolarDensity * water.MolarMass, mass.MassDensity, 1e-14);
    }

    [TestMethod]
    public void Derivatives_are_those_of_the_interpolated_values()
    {
        GridTableModel water = SampleTables.Water(TableInterpolation.Bicubic);
        const double Step = 0.01;
        GridTableState state = water.StateAt(T, 600, P, 1e6);
        double difference = water.StateAt(T, 600 + Step, P, 1e6)[H] - water.StateAt(T, 600 - Step, P, 1e6)[H];

        Close.AssertAreClose(difference / (2 * Step), state.PartialDerivative(H, T, P), 1e-7);
        Close.AssertAreClose(
            1, state.PartialDerivative(H, T, Rho) * state.PartialDerivative(T, H, Rho), 1e-13);
        Close.AssertAreClose(
            state.PartialDerivative(H, T, P) / water.MolarMass, state.PartialDerivative(Property.MassEnthalpy, T, P), 1e-14);
    }

    [TestMethod]
    [DataRow(TableInterpolation.Bicubic)]
    [DataRow(TableInterpolation.TaylorSeries)]
    public void An_imposed_phase_may_lie_a_little_beyond_the_saturation_curve(TableInterpolation method)
    {
        GridTableModel propane = SampleTables.Propane(method); // Boils at 300.09 K under 1 MPa.
        FluidState hotLiquid = propane.Source.StateAt(T, 302, P, 1e6, Phase.Liquid);
        FluidState coldGas = propane.Source.StateAt(T, 298, P, 1e6, Phase.Gas);

        Close.AssertAreClose(
            hotLiquid.MolarDensity, propane.StateAt(T, 302, P, 1e6, Phase.Liquid).MolarDensity, 1e-3);
        Close.AssertAreClose(
            hotLiquid.MolarDensity, propane.StateAt(P, 1e6, H, hotLiquid[H], Phase.Liquid).MolarDensity, 1e-3);
        // The nearest point of the gas has a pressure of 0.8 MPa. A Taylor series is not exact at such a distance.
        Close.AssertAreClose(
            coldGas.MolarDensity,
            propane.StateAt(T, 298, P, 1e6, Phase.Gas).MolarDensity,
            method == TableInterpolation.Bicubic ? 1e-3 : 5e-3);
        Assert.IsNotNull(propane.StateAt(P, 1e6, H, hotLiquid[H]).VapourQuality);
    }

    [TestMethod]
    public void The_methods_share_the_tables()
    {
        GridTableModel bicubic = SampleTables.Water(TableInterpolation.Bicubic);

        GridTableModel taylor = bicubic.With(TableInterpolation.TaylorSeries);

        Assert.AreSame(bicubic.Tables, taylor.Tables);
        Assert.AreEqual(TableInterpolation.TaylorSeries, taylor.Interpolation);
        Assert.AreNotEqual(bicubic.StateAt(T, 456, P, 1e5).MolarDensity, taylor.StateAt(T, 456, P, 1e5).MolarDensity);
    }

    [TestMethod]
    public void Many_threads_can_use_a_model_from_the_beginning()
    {
        var options = new GridTableOptions { ColumnCount = 20, RowCount = 20 };
        GridTableModel shared = GridTableModel.Create(Fluid.LoadPure("Argon"), TableInterpolation.Bicubic, options);
        double[] densities = new double[200];
        Parallel.For(0, densities.Length, i => densities[i] = shared.StateAt(T, 200 + i, P, 1e5).MolarDensity);

        GridTableModel alone = GridTableModel.Create(Fluid.LoadPure("Argon"), TableInterpolation.Bicubic, options).Prepare();

        for (int i = 0; i < densities.Length; i++)
        {
            Assert.AreEqual(alone.StateAt(T, 200 + i, P, 1e5).MolarDensity, densities[i]);
        }
    }

    [TestMethod]
    [DataRow(CubicEquation.PengRobinson)]
    [DataRow(CubicEquation.SoaveRedlichKwong)]
    public void Tables_of_a_cubic_equation_are_possible(CubicEquation equation)
    {
        CubicModel source = CubicModel.Create(equation, [CubicFluid.Find("n-Butane")], new Composition(1));

        // The table reaches to more than 6000 K, so it needs many columns.
        var options = new GridTableOptions { ColumnCount = 200, RowCount = 60 };
        GridTableModel butane = GridTableModel.Create(source, TableInterpolation.Bicubic, options);

        Close.AssertAreClose(
            source.StateAt(T, 400, P, 1e6).MolarDensity, butane.StateAt(T, 400, P, 1e6).MolarDensity, 1e-4);
        Close.AssertAreClose(
            source.StateAt(P, 1e6, Q, 1).MolarDensity, butane.StateAt(P, 1e6, Q, 1).MolarDensity, 1e-6);
    }
}
