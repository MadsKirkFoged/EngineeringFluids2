using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Tables.Grids;

/// <summary>Calculates the tables for a fluid with one phase.</summary>
internal static class UniformTableBuilder
{
    /// <summary>
    /// The largest step of the enthalpy, relative to R·Tc. The heat of vaporisation is 5 to 15 times R·Tc, so with larger steps
    /// a table cannot even tell a liquid from a gas.
    /// </summary>
    private const double LargestStepOfEnthalpy = 20;

    /// <summary>In K.</summary>
    private const double ToleranceOfTemperature = 1e-3;

    /// <summary>Creates an empty table with the grid that fits to a fluid.</summary>
    /// <param name="variable">The variable of the columns: enthalpy or temperature.</param>
    /// <param name="source">The fluid.</param>
    /// <param name="limits">Its range.</param>
    /// <param name="options">The number of points.</param>
    /// <exception cref="SolutionNotFoundException">The points would be so far apart that the table is useless.</exception>
    public static UniformTable CreateGrid(
        Property variable, FluidModel source, TableLimits limits, GridTableOptions options)
    {
        (double lowest, double highest) = variable == Property.Temperature
            ? (limits.LowestTemperature, limits.HighestTemperature)
            : (EnthalpyOfColdestLiquid(source, limits), HighestEnthalpy(source, limits));
        if (variable == Property.MolarEnthalpy)
        {
            ThrowIfTooCoarse((highest - lowest) / (options.ColumnCount - 1), source, limits);
        }

        return new UniformTable(
            variable,
            GridAxis.Linear(lowest, highest, options.ColumnCount),
            GridAxis.Logarithmic(limits.LowestPressure, limits.HighestPressure, options.RowCount),
            limits);
    }

    /// <summary>
    /// Some cubic equations have a heat capacity that was fitted to low temperatures and becomes enormous at the end of the table.
    /// Then nearly all of its enthalpies belong to temperatures that nobody needs.
    /// </summary>
    private static void ThrowIfTooCoarse(double step, FluidModel source, TableLimits limits)
    {
        double largest = LargestStepOfEnthalpy * source.Constant(Property.GasConstant) * limits.CriticalTemperature;
        if (step > largest)
        {
            throw new SolutionNotFoundException(
                $"A table of enthalpy and pressure for {source.Name} is useless, because its points would be {step} J/mol "
                + $"apart: its heat capacity becomes enormous towards {limits.HighestTemperature} K. Use the equations "
                + $"themselves, or many more columns.");
        }
    }

    /// <summary>Calculates all points.</summary>
    /// <remarks>
    /// Every thread writes only the points of its own columns, so the result does not depend on their number.
    /// </remarks>
    public static void Fill(UniformTable table, FluidModel source) =>
        Parallel.For(0, table.Columns.Count, column =>
        {
            for (int row = 0; row < table.Rows.Count; row++)
            {
                FillNode(table, source, new GridPosition(column, row));
            }
        });

    private static double EnthalpyOfColdestLiquid(FluidModel source, TableLimits limits) =>
        source.StateAt(Property.Temperature, limits.LowestTemperature, Property.MolarQuality, 0)[Property.MolarEnthalpy];

    /// <summary>
    /// At the highest temperature, the enthalpy may rise or fall with pressure. So it is that of an almost ideal gas or that at
    /// the highest pressure.
    /// </summary>
    private static double HighestEnthalpy(FluidModel source, TableLimits limits)
    {
        FluidState thin = source.StateAt(
            Property.MolarDensity, FluidLimits.NearlyZeroDensity, Property.Temperature, limits.HighestTemperature);
        FluidState dense = source.StateAt(
            Property.Pressure, limits.HighestPressure, Property.Temperature, limits.HighestTemperature);
        return Math.Max(thin[Property.MolarEnthalpy], dense[Property.MolarEnthalpy]);
    }

    private static void FillNode(UniformTable table, FluidModel source, GridPosition node)
    {
        int index = table.IndexOf(node);
        FluidState? state = FindState(table, source, node);
        Property[] properties = [.. UniformTable.StoredProperties(table.Variable)];
        NodeValues[]? values = state is null ? null : ValuesOrNull(state, table.Variable, properties);
        for (int i = 0; i < properties.Length; i++)
        {
            table.AllValuesOf(properties[i])[index] = values is not null ? values[i] : NodeValues.Hole;
        }

        foreach (Property property in UniformTable.TransportProperties)
        {
            table.AllTransportOf(property)[index] = values is not null ? ValueOrNaN(state!, property) : double.NaN;
        }
    }

    /// <summary>Returns the state at a point, or null if there is none with a single phase.</summary>
    private static FluidState? FindState(UniformTable table, FluidModel source, GridPosition node)
    {
        try
        {
            FluidState state = source.StateAt(
                table.Variable, table.Columns[node.Column], Property.Pressure, table.Rows[node.Row]);

            // Cubic equations also give states that are colder than their range, if enthalpy and pressure are known. The points
            // of the first column may be colder by a hair's breadth, and the original has the same limit.
            bool isTooCold = source is CubicModel
                && state.Temperature < table.Limits.LowestTemperature - ToleranceOfTemperature;
            return state.VapourQuality is null && !isTooCold ? state : null;
        }
        catch (FluidPropertyException)
        {
            return null; // For example, the fluid would be frozen.
        }
    }

    /// <summary>
    /// Returns all properties with their derivatives. If only one of them does not exist, the whole point is a hole.
    /// </summary>
    private static NodeValues[]? ValuesOrNull(FluidState state, Property variable, Property[] properties)
    {
        try
        {
            NodeValues[] values = [.. properties.Select(property => ValuesOf(state, property, variable))];
            return Array.TrueForAll(values, value => value.IsFinite) ? values : null;
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }

    private static NodeValues ValuesOf(FluidState state, Property property, Property x)
    {
        const Property Y = Property.Pressure;
        return new NodeValues(
            state[property],
            state.PartialDerivative(property, x, Y),
            state.PartialDerivative(property, Y, x),
            state.SecondPartialDerivative(property, x, Y, x, Y),
            state.SecondPartialDerivative(property, x, Y, Y, x),
            state.SecondPartialDerivative(property, Y, x, Y, x));
    }

    /// <summary>Some fluids have no equation for a transport property, or one that does not reach as far as the table.</summary>
    internal static double ValueOrNaN(FluidState state, Property property)
    {
        try
        {
            return state[property];
        }
        catch (FluidPropertyException)
        {
            return double.NaN;
        }
    }
}
