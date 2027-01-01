using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>Boiling and condensing fluids.</summary>
[TestClass]
public sealed class SaturatedTableStateTests
{
    private static GridTableModel Water => SampleTables.Water(TableInterpolation.Bicubic);

    [TestMethod]
    [DataRow(700, 0, 1e-7)]
    [DataRow(1e5, 1, 1e-7)]
    [DataRow(1e6, 0.3, 1e-7)]
    [DataRow(2.1e7, 0.8, 1e-4)] // Close to the critical point the curve bends strongly.
    public void The_saturation_table_agrees_with_the_equations(double pressure, double quality, double tolerance)
    {
        FluidState expected = Water.Source.StateAt(P, pressure, Q, quality);

        GridTableState state = Water.StateAt(P, pressure, Q, quality);
        GridTableState fromTemperature = Water.StateAt(T, expected.Temperature, Q, quality);

        Assert.AreEqual(quality, state.VapourQuality);
        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        foreach (Property property in new[] { T, P, Rho, H, S, U, Property.SurfaceTension })
        {
            Close.AssertAreClose(expected[property], state[property], tolerance, property.ToString());
            Close.AssertAreClose(expected[property], fromTemperature[property], tolerance, property.ToString());
        }
    }

    [TestMethod]
    [DataRow(Property.MolarIsobaricHeatCapacity)]
    [DataRow(Property.MolarIsochoricHeatCapacity)]
    [DataRow(Property.SpeedOfSound)]
    [DataRow(Property.Viscosity)]
    [DataRow(Property.ThermalConductivity)]
    [DataRow(Property.PrandtlNumber)]
    public void Saturated_liquid_and_vapour_have_all_properties(Property property)
    {
        var state = (SaturatedTableState)Water.StateAt(P, 1e6, Q, 0.5);

        Close.AssertAreClose(Water.Source.StateAt(P, 1e6, Q, 0)[property], state.Liquid[property], 1e-7);
        Close.AssertAreClose(Water.Source.StateAt(P, 1e6, Q, 1)[property], state.Vapour[property], 1e-7);
    }

    [TestMethod]
    [DataRow(P, H)]
    [DataRow(P, S)]
    [DataRow(P, U)]
    [DataRow(P, Rho)]
    [DataRow(T, S)]
    [DataRow(T, Rho)]
    public void Every_pair_of_inputs_gives_the_vapour_quality(Property first, Property second)
    {
        FluidState expected = Water.Source.StateAt(P, 5e5, Q, 0.4);

        GridTableState state = Water.StateAt(first, expected[first], second, expected[second]);

        Close.AssertAreClose(0.4, state.VapourQuality!.Value, 1e-7);
        Close.AssertAreClose(expected.MolarDensity, state.MolarDensity, 1e-7);
    }

    [TestMethod]
    public void Derivatives_of_two_phases_agree_with_the_equations()
    {
        var expected = (PureFluidState)Water.Source.StateAt(P, 5e5, Q, 0.4);
        var state = (SaturatedTableState)Water.StateAt(P, 5e5, Q, 0.4);

        Close.AssertAreClose(expected.PartialDerivative(Rho, H, P), state.PartialDerivative(Rho, H, P), 1e-7);
        Close.AssertAreClose(expected.PartialDerivative(Rho, P, H), state.PartialDerivative(Rho, P, H), 1e-5);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state.PartialDerivative(S, P, H));
        Assert.ThrowsException<PropertyNotAvailableException>(() => state.Liquid.PartialDerivative(Rho, P, H));
    }

    [TestMethod]
    public void Derivatives_along_the_saturation_curve_agree_with_the_equations()
    {
        FluidState expected = Water.Source.StateAt(P, 5e5, Q, 1);
        GridTableState state = Water.StateAt(P, 5e5, Q, 1);
        foreach (Property property in new[] { Rho, H, S, U })
        {
            Close.AssertAreClose(expected.SaturationDerivative(property, P), state.SaturationDerivative(property, P), 1e-5);
            Close.AssertAreClose(expected.SaturationDerivative(property, T), state.SaturationDerivative(property, T), 1e-5);
        }

        Close.AssertAreClose(expected.SaturationDerivative(P, T), state.SaturationDerivative(P, T), 1e-6);
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => Water.StateAt(P, 5e5, Q, 0.5).SaturationDerivative(H, P));
    }

    [TestMethod]
    public void A_blend_boils_and_condenses_at_different_temperatures()
    {
        GridTableModel air = GridTableModel.Create(
            Fluid.LoadPure("Air"),
            TableInterpolation.Bicubic,
            new GridTableOptions { ColumnCount = 20, RowCount = 20 });
        double bubble = air.Source.StateAt(P, 1e5, Q, 0).Temperature;
        double dew = air.Source.StateAt(P, 1e5, Q, 1).Temperature;

        GridTableState middle = air.StateAt(P, 1e5, Q, 0.5);

        Assert.IsTrue(dew > bubble + 2);
        Close.AssertAreClose((bubble + dew) / 2, middle.Temperature, 1e-7);
        Assert.ThrowsException<AmbiguousStateException>(() => air.StateAt(T, (bubble + dew) / 2, P, 1e5));
    }

    [TestMethod]
    public void A_blend_has_a_surface_tension_for_every_vapour_quality()
    {
        GridTableModel refrigerant = SampleTables.Refrigerant(TableInterpolation.Bicubic);
        double ofLiquid = refrigerant.Source.StateAt(T, 280, Q, 0)[Property.SurfaceTension];

        Close.AssertAreClose(ofLiquid, refrigerant.StateAt(T, 280, Q, 0.5)[Property.SurfaceTension], 1e-12);
    }

    /// <summary>
    /// The first and the last pressure of the curve belong to it. Rounded, they were a hair inside for these fluids. At the first one
    /// the tables then mixed liquid and vapour: 292.5 instead of 618.1 mol/m³ for carbon dioxide.
    /// </summary>
    [TestMethod]
    [DataRow("CarbonDioxide")]
    [DataRow("n-Propane")]
    [DataRow("Nitrogen")]
    public void A_fluid_boils_at_both_ends_of_the_curve(string fluid)
    {
        FluidModel source = Fluid.LoadPure(fluid);
        var options = new GridTableOptions { ColumnCount = 25, RowCount = 20 };
        GridTableModel tables = GridTableModel.Create(source, TableInterpolation.Bicubic, options);
        double lowest = source.StateAt(T, source.Constant(Property.TriplePointTemperature), Q, 0).Pressure;
        FluidState expected = source.StateAt(P, lowest, Q, 0.5);

        foreach (Property known in new[] { Q, H, S, Rho })
        {
            GridTableState actual = tables.StateAt(P, lowest, known, expected[known]);
            Assert.AreEqual(Phase.TwoPhase, actual.Phase, known.ToString());
            Close.AssertAreClose(expected.MolarDensity, actual.MolarDensity, 1e-9, known.ToString());
        }

        Assert.ThrowsException<AmbiguousStateException>(() => tables.StateAt(P, lowest, T, expected.Temperature));
        double critical = tables.StateAt(P, source.Constant(Property.CriticalPressure), Q, 0).Temperature;
        Close.AssertAreClose(source.Constant(Property.CriticalTemperature), critical, 1e-9);
    }

    [TestMethod]
    public void The_curve_ends_at_the_critical_point()
    {
        double criticalPressure = Water.Constant(Property.CriticalPressure);

        GridTableState critical = Water.StateAt(P, criticalPressure, Q, 0);

        Close.AssertAreClose(Water.Constant(Property.CriticalTemperature), critical.Temperature, 1e-9);
        Assert.ThrowsException<OutOfRangeException>(() => Water.StateAt(P, 1.0001 * criticalPressure, Q, 0));
        Assert.ThrowsException<PropertyNotAvailableException>(() => critical[Property.MolarIsobaricHeatCapacity]);
    }

    /// <summary>09-T13. The original has two different derivatives of the same state.</summary>
    [TestMethod]
    public void The_derivative_of_a_boiling_blend_does_not_depend_on_the_inputs()
    {
        var grid = new GridTableOptions { ColumnCount = 100, RowCount = 80 };
        GridTableModel blend = GridTableModel.Create(Fluid.LoadPure("R407C"), TableInterpolation.Bicubic, grid);

        GridTableState fromTemperature = blend.StateAt(T, 339.1478832050574, Rho, 3604.9031464030295);
        GridTableState fromPressure = blend.StateAt(P, fromTemperature.Pressure, Q, fromTemperature.VapourQuality!.Value);

        Close.AssertAreClose(0.00223392200519, fromTemperature.PartialDerivative(Rho, P, H), 1e-9);
        Close.AssertAreClose(0.00223392200519, fromPressure.PartialDerivative(Rho, P, H), 1e-9);
    }
}
