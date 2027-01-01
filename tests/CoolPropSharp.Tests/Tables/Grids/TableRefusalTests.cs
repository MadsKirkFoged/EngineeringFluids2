using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>What tables cannot do ends with an explanation, and never with a wrong number.</summary>
[TestClass]
public sealed class TableRefusalTests
{
    private static GridTableModel Water => SampleTables.Water(TableInterpolation.Bicubic);

    [TestMethod]
    public void Only_one_fluid_with_a_Helmholtz_or_cubic_equation_can_have_tables()
    {
        FluidModel[] sources = [Fluid.Load("IF97::Water"), Fluid.Load("Methane[0.6]&Ethane[0.4]"), Water];
        foreach (FluidModel source in sources)
        {
            var error = Assert.ThrowsException<UnsupportedModelException>(
                () => GridTableModel.Create(source, TableInterpolation.Bicubic));

            StringAssert.Contains(error.Message, "HEOS");
        }
    }

    [TestMethod]
    [DataRow(T, 5000, P, 1e5)]
    [DataRow(T, 200, P, 1e5)]
    [DataRow(T, 300, P, 1e10)]
    [DataRow(P, 1e5, H, 1e7)]
    [DataRow(P, 3e7, Q, 0.5)]
    [DataRow(T, 700, Q, 0)]
    public void A_state_outside_the_tables_is_refused(Property first, double a, Property second, double b)
    {
        var error = Assert.ThrowsException<OutOfRangeException>(() => Water.StateAt(first, a, second, b));

        StringAssert.Contains(error.Message, "extends from");
    }

    [TestMethod]
    public void Pressure_and_temperature_of_boiling_do_not_determine_a_state()
    {
        double boiling = Water.StateAt(P, 2e5, Q, 0).Temperature;

        // Grids, surfaces and equations throw the same exception, so that a user can exchange them.
        foreach (FluidModel water in new[] { Water, Water.Source, Surfaces.SampleSurfaces.IndustrialWater })
        {
            double temperature = water == Water ? boiling : water.StateAt(P, 2e5, Q, 0).Temperature;
            Assert.ThrowsException<AmbiguousStateException>(() => water.StateAt(P, 2e5, T, temperature), water.ToString());
        }
    }

    [TestMethod]
    public void An_imposed_mixture_of_both_phases_is_not_said_to_boil_at_any_pressure_and_temperature()
    {
        var error = Assert.ThrowsException<UnsupportedInputException>(
            () => Water.StateAt(T, 500, P, 1e5, Phase.TwoPhase));

        StringAssert.Contains(error.Message, "do not determine a mixture");
    }

    [TestMethod]
    public void No_message_contains_the_name_of_an_internal_type()
    {
        // This small table has the state between two frozen points. It is a cold liquid above the critical pressure.
        GridTableModel nitrogen = SampleTables.Create("Nitrogen", 60, 40);

        var error = Assert.ThrowsException<OutOfRangeException>(
            () => nitrogen.StateAt(T, 65.55626552990947, P, 4905707.591843794));

        StringAssert.Contains(error.Message, "frozen");
    }

    [TestMethod]
    public void A_table_of_enthalpy_with_enormous_steps_is_refused()
    {
        // With SRK the ideal gas of D5 has an enthalpy of 6e8 J/mol at the end of the table.
        GridTableModel d5 = SampleTables.Create("SRK::D5", 200, 200);

        var error = Assert.ThrowsException<SolutionNotFoundException>(() => d5.StateAt(P, 1e5, H, 50_000));

        StringAssert.Contains(error.Message, "useless");
    }

    [TestMethod]
    [DataRow(H, 50_000, S, 100)]
    [DataRow(T, 500, H, 50_000)]
    [DataRow(T, 500, U, 50_000)]
    [DataRow(H, 50_000, Q, 0.5)]
    public void Pairs_without_a_search_are_refused(Property first, double a, Property second, double b) =>
        Assert.ThrowsException<UnsupportedInputException>(() => Water.StateAt(first, a, second, b));

    [TestMethod]
    [DataRow(Property.MolarGibbsEnergy)]
    [DataRow(Property.CompressibilityFactor)]
    [DataRow(Property.SecondVirialCoefficient)]
    public void Properties_that_are_not_stored_are_refused(Property property)
    {
        var error = Assert.ThrowsException<PropertyNotAvailableException>(() => Water.StateAt(T, 500, P, 1e5)[property]);

        StringAssert.Contains(error.Message, nameof(GridTableModel.Source));
    }

    [TestMethod]
    public void A_gas_has_neither_quality_nor_surface_tension()
    {
        GridTableState steam = Water.StateAt(T, 500, P, 1e5);

        Assert.ThrowsException<PropertyNotAvailableException>(() => steam[Q]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => steam[Property.SurfaceTension]);
    }

    [TestMethod]
    public void A_mixture_of_liquid_and_vapour_has_no_heat_capacity_or_viscosity()
    {
        GridTableState boiling = Water.StateAt(P, 1e5, Q, 0.5);

        Assert.ThrowsException<PropertyNotAvailableException>(() => boiling[Property.MolarIsobaricHeatCapacity]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => boiling[Property.SpeedOfSound]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => boiling[Property.Viscosity]);
    }

    [TestMethod]
    public void A_fluid_without_an_equation_for_the_viscosity_says_so()
    {
        var options = new GridTableOptions { ColumnCount = 30, RowCount = 30 };
        GridTableModel refrigerant = GridTableModel.Create(Fluid.LoadPure("R113"), TableInterpolation.Bicubic, options);

        Assert.ThrowsException<PropertyNotAvailableException>(
            () => refrigerant.StateAt(T, 350, P, 1e5)[Property.Viscosity]);
    }

    [TestMethod]
    public void Water_far_below_its_melting_temperature_is_refused()
    {
        GridTableModel water = SampleTables.UsualWater(TableInterpolation.Bicubic);

        Assert.ThrowsException<OutOfRangeException>(() => water.StateAt(T, 280, P, 9e8)); // It melts at 298 K.
    }
}
