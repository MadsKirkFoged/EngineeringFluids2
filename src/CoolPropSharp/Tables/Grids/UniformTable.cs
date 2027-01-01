namespace CoolPropSharp.Tables.Grids;

/// <summary>
/// The properties of a fluid with one phase at the points of a grid. One variable is the pressure, the other one is the
/// enthalpy or the temperature.
/// </summary>
/// <remarks>
/// <para>
/// The letter x stands for the enthalpy or temperature of a column and y for the pressure of a row. The columns have the same
/// distance, the rows the same ratio.
/// </para>
/// <para>A point where the fluid has two phases, or where the equation of state fails, has no values. It is a hole.</para>
/// </remarks>
internal sealed class UniformTable
{
    /// <summary>The properties of which one or two are the variables of a table, and the others are its contents.</summary>
    private static readonly Property[] s_thermodynamic =
    [
        Property.Temperature,
        Property.MolarDensity,
        Property.MolarEnthalpy,
        Property.MolarEntropy,
        Property.MolarInternalEnergy,
    ];

    private readonly Dictionary<Property, NodeValues[]> _values;
    private readonly NodeValues[] _densities;
    private readonly Dictionary<Property, double[]> _transport;

    /// <param name="variable">Enthalpy or temperature, the variable of the columns.</param>
    /// <param name="columns">Its values.</param>
    /// <param name="rows">The pressures.</param>
    /// <param name="limits">The range and the critical point of the fluid.</param>
    public UniformTable(Property variable, GridAxis columns, GridAxis rows, TableLimits limits)
    {
        Variable = variable;
        Columns = columns;
        Rows = rows;
        Limits = limits;
        int count = columns.Count * rows.Count;
        _values = StoredProperties(variable).ToDictionary(property => property, _ => new NodeValues[count]);
        _densities = _values[Property.MolarDensity];
        _transport = TransportProperties.ToDictionary(property => property, _ => new double[count]);
    }

    /// <summary>The properties that are stored without derivatives.</summary>
    public static IReadOnlyList<Property> TransportProperties { get; } =
        [Property.Viscosity, Property.ThermalConductivity];

    /// <summary>Enthalpy or temperature, the variable of the columns.</summary>
    public Property Variable { get; }

    /// <summary>
    /// Whether liquid and gas are direct neighbours. In a table of enthalpy, a boiling fluid lies between them.
    /// </summary>
    public bool JumpsAtSaturation => Variable == Property.Temperature;

    public GridAxis Columns { get; }

    /// <summary>The pressures.</summary>
    public GridAxis Rows { get; }

    public TableLimits Limits { get; }

    /// <summary>The properties that a table with the given variable contains together with their derivatives.</summary>
    public static IEnumerable<Property> StoredProperties(Property variable) =>
        s_thermodynamic.Where(property => property != variable);

    /// <summary>Whether a property is one of a table, either as a variable or as contents.</summary>
    public static bool Contains(Property property) => s_thermodynamic.Contains(property);

    /// <summary>Values and derivatives at a point, all NaN in a hole.</summary>
    public NodeValues ValuesOf(Property property, GridPosition node) => _values[property][IndexOf(node)];

    /// <summary>Viscosity or thermal conductivity at a point, or NaN if it is not known.</summary>
    public double TransportOf(Property property, GridPosition node) => _transport[property][IndexOf(node)];

    public double DensityAt(GridPosition node) => _densities[IndexOf(node)].Value;

    /// <summary>Whether a point has values.</summary>
    public bool HasValues(GridPosition node) => !double.IsNaN(DensityAt(node));

    /// <summary>Whether a point belongs to a side of the saturation curve.</summary>
    /// <remarks>
    /// Above the critical point a liquid turns into a gas without a jump, so points there belong to both sides. In a table of
    /// enthalpy this is the whole range above the critical pressure.
    /// </remarks>
    public bool IsOnSide(GridPosition node, FluidSide side)
    {
        bool isSupercritical = Rows[node.Row] >= Limits.CriticalPressure
            && (!JumpsAtSaturation || Columns[node.Column] >= Limits.CriticalTemperature);
        return isSupercritical || Limits.IsOnSide(DensityAt(node), side);
    }

    /// <summary>Whether the density hardly changes with pressure: by a tenth of the relative change of the pressure.</summary>
    public bool IsNearlyIncompressible(GridPosition node)
    {
        const double Small = 0.1;
        NodeValues density = ValuesOf(Property.MolarDensity, node);
        return Math.Abs(density.Y * Rows[node.Row]) <= Small * density.Value;
    }


    /// <summary>All numbers of one property, column by column. The table is filled and stored with them.</summary>
    public NodeValues[] AllValuesOf(Property property) => _values[property];

    /// <inheritdoc cref="AllValuesOf"/>
    public double[] AllTransportOf(Property property) => _transport[property];

    public int IndexOf(GridPosition node) => node.Column * Rows.Count + node.Row;
}
