namespace CoolPropSharp.Tables.Grids;

/// <summary>
/// The three tables of a fluid. Each is calculated, or read from a file, when it is needed for the first time.
/// </summary>
internal sealed class GridTables
{
    private readonly Lazy<TableLimits> _limits;
    private readonly Lazy<SaturationTable> _saturation;
    private readonly Lazy<UniformTable> _ofEnthalpy;
    private readonly Lazy<UniformTable> _ofTemperature;

    /// <param name="source">The fluid.</param>
    /// <param name="options">The size of the tables.</param>
    /// <param name="store">Where they are stored, or null to keep them in memory only.</param>
    public GridTables(FluidModel source, GridTableOptions options, GridStore? store)
    {
        _limits = new(() => TableLimits.Of(source));
        _saturation = new(() => SaturationTableBuilder.Create(source, Limits));
        _ofEnthalpy = new(() => Create(Property.MolarEnthalpy));
        _ofTemperature = new(() => Create(Property.Temperature));

        UniformTable Create(Property variable)
        {
            UniformTable table = UniformTableBuilder.CreateGrid(variable, source, Limits, options);
            if (store is null)
            {
                UniformTableBuilder.Fill(table, source);
            }
            else
            {
                store.Fill(table);
            }

            return table;
        }
    }

    public TableLimits Limits => _limits.Value;

    /// <summary>
    /// Saturated liquid and vapour. This table is never stored, because it is calculated in a moment.
    /// </summary>
    public SaturationTable Saturation => _saturation.Value;

    /// <summary>The fluid with one phase as a function of enthalpy and pressure.</summary>
    public UniformTable OfEnthalpy => _ofEnthalpy.Value;

    /// <summary>The fluid with one phase as a function of temperature and pressure.</summary>
    public UniformTable OfTemperature => _ofTemperature.Value;
}
