using System.Collections.Frozen;
using System.Runtime.ExceptionServices;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Calculates the tables of a surface.</summary>
/// <remarks>
/// Each node and each table is calculated independently of the others, so the result is the same whatever the number of
/// threads is.
/// </remarks>
/// <param name="maximumThreads">Number of threads, or -1 for as many as the computer can run at once.</param>
internal sealed class SurfaceBuilder(int maximumThreads = -1)
{
    private readonly ParallelOptions _parallel = new() { MaxDegreeOfParallelism = maximumThreads };

    /// <exception cref="SolutionNotFoundException">A property cannot be calculated anywhere in a region.</exception>
    public Surface Build(SurfacePlan plan)
    {
        int rowCount = plan.Across.Count;
        NodeRow[][] rowsOfRegions = [.. plan.Regions.Select(_ => new NodeRow[rowCount])];
        ForEach(plan.Regions.Length * rowCount, i =>
        {
            (int region, int row) = Math.DivRem(i, rowCount);
            rowsOfRegions[region][row] = NodeRow.Calculate(plan, plan.Regions[region], row);
        });

        int propertyCount = plan.Properties.Length;
        var tables = new DecomposedTable[plan.Regions.Length * propertyCount];
        ForEach(tables.Length, i =>
        {
            (int region, int property) = Math.DivRem(i, propertyCount);
            tables[i] = Decompose(plan, region, property, rowsOfRegions[region]);
        });

        return Assemble(plan, tables);
    }

    /// <summary>Combines finished tables with the regions they belong to.</summary>
    /// <param name="plan">The regions and properties.</param>
    /// <param name="tables">All tables of the first region, then those of the second one, and so on.</param>
    public static Surface Assemble(SurfacePlan plan, IReadOnlyList<DecomposedTable> tables) => new(
        plan.Kind,
        [
            .. plan.Regions.Select((region, r) => new TabulatedRegion(
                region,
                plan.Across,
                plan.Along,
                plan.Properties
                    .Select((property, k) => (property, table: tables[r * plan.Properties.Length + k]))
                    .ToFrozenDictionary(pair => pair.property, pair => pair.table))),
        ]);

    /// <summary>Runs an action for each index, with several threads.</summary>
    private void ForEach(int count, Action<int> action)
    {
        try
        {
            Parallel.For(0, count, _parallel, action);
        }
        catch (AggregateException failures)
        {
            // The threads may fail for the same reason. The caller gets the exception as if there were only one thread.
            ExceptionDispatchInfo.Throw(failures.InnerExceptions[0]);
        }
    }

    private static DecomposedTable Decompose(SurfacePlan plan, int region, int property, NodeRow[] rows)
    {
        double[][] values = Array.ConvertAll(rows, row => row.ValuesOf(property));
        if (!HoleFiller.TryFill(values, Array.ConvertAll(rows, row => row.EstimatesOf(property))))
        {
            throw new SolutionNotFoundException(
                $"{plan.Properties[property]} of {plan.Source.Model.Name} cannot be calculated anywhere in the region "
                + $"'{plan.Regions[region].Name}', so there is no table for it.");
        }

        return DecomposedTable.Of(
            values, SurfaceKind.IsLogarithmic(plan.Properties[property]), plan.Across, plan.Along, plan.Rank);
    }
}

/// <summary>The sampled values at the nodes with the same position across a region.</summary>
internal sealed class NodeRow
{
    /// <summary>
    /// A node without a value. Some states cannot be calculated, for example those of a solid. NaN stays inside the
    /// construction of the tables; <see cref="HoleFiller"/> removes it.
    /// </summary>
    public const double Hole = double.NaN;

    /// <summary>For each property its values along the row.</summary>
    private readonly double[][] _values;

    /// <summary>For each property its estimates along the row.</summary>
    private readonly double[][] _estimates;

    private NodeRow(double[][] values, double[][] estimates)
    {
        _values = values;
        _estimates = estimates;
    }

    /// <summary>The values of a property, or their logarithms.</summary>
    /// <param name="property">Its index in the plan.</param>
    public double[] ValuesOf(int property) => _values[property];

    /// <summary>
    /// Estimates of a property, or their logarithms, at its holes and beside them. All others are holes themselves.
    /// </summary>
    /// <param name="property">Its index in the plan.</param>
    public double[] EstimatesOf(int property) => _estimates[property];

    /// <summary>Calculates the states of a row.</summary>
    public static NodeRow Calculate(SurfacePlan plan, Region region, int row)
    {
        UnitPoint PositionOf(int column) => new(plan.Along[column], plan.Across[row]);
        double[][] nodes = [.. Enumerable.Range(0, plan.Along.Count)
            .Select(column => CalculateNode(plan, region, PositionOf(column)))];

        bool HasHole(int column) =>
            column >= 0 && column < nodes.Length && Array.Exists(nodes[column], double.IsNaN);
        double[][] estimates = [.. Enumerable.Range(0, nodes.Length)
            .Select(column => HasHole(column - 1) || HasHole(column) || HasHole(column + 1)
                ? EstimateNode(plan, region, PositionOf(column))
                : NoValues(plan))];
        return new NodeRow(ByProperty(plan, nodes), ByProperty(plan, estimates));
    }

    private static double[][] ByProperty(SurfacePlan plan, double[][] nodes) =>
        [.. plan.Properties.Select((_, property) => Array.ConvertAll(nodes, node => node[property]))];

    private static double[] NoValues(SurfacePlan plan) => [.. Enumerable.Repeat(Hole, plan.Properties.Length)];

    /// <summary>Calculates all properties at one node. A property that cannot be calculated is a hole.</summary>
    /// <remarks>When one property fails, those that follow are not tried any more, as in the original.</remarks>
    public static double[] CalculateNode(SurfacePlan plan, Region region, UnitPoint position) =>
        CalculateNode(plan, region, position, plan.Source.StateAt);

    /// <summary>Estimates the properties at one node, as far as the source can.</summary>
    private static double[] EstimateNode(SurfacePlan plan, Region region, UnitPoint position) =>
        plan.Source.HasEstimates
            ? CalculateNode(plan, region, position, plan.Source.EstimateAt)
            : NoValues(plan);

    private static double[] CalculateNode(
        SurfacePlan plan, Region region, UnitPoint position, Func<SurfaceKind, double, double, FluidState> calculate)
    {
        double[] values = NoValues(plan);
        (double primary, double secondary) = region.At(position);
        try
        {
            FluidState state = calculate(plan.Kind, primary, secondary);
            if (state.VapourQuality is > 0 and < 1 || state.Phase == region.Excluded)
            {
                return values;
            }

            for (int i = 0; i < values.Length; i++)
            {
                double value = state[plan.Properties[i]];
                bool isLogarithmic = SurfaceKind.IsLogarithmic(plan.Properties[i]);
                double stored = !isLogarithmic ? value : value > 0 ? Math.Log(value) : Hole;
                values[i] = double.IsFinite(stored) ? stored : Hole;
            }
        }
        catch (FluidPropertyException)
        {
            // The values that are missing stay holes.
        }

        return values;
    }
}
