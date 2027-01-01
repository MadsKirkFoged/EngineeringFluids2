namespace CoolPropSharp.Tables.Grids;

/// <summary>
/// Finds a state in the grids from two known properties: first whether the fluid boils, then its place in the table, and last
/// whether this place is plausible.
/// </summary>
/// <remarks>
/// docs/GRID-SEARCH.md lists all steps with the reason for their order. Surfaces have a
/// <see cref="Surfaces.SurfaceStateFinder"/>.
/// </remarks>
internal sealed class GridStateFinder
{
    private readonly GridTables _tables;
    private readonly Lazy<InterpolatedTable> _ofEnthalpy;
    private readonly Lazy<InterpolatedTable> _ofTemperature;
    private readonly Lazy<SaturationCheck> _check;

    public GridStateFinder(GridTables tables, TableInterpolation method)
    {
        _tables = tables;
        _ofEnthalpy = new(() => new InterpolatedTable(tables.OfEnthalpy, method, tables.Saturation));
        _ofTemperature = new(() => new InterpolatedTable(tables.OfTemperature, method, tables.Saturation));
        _check = new(() => new SaturationCheck(tables.Limits, tables.Saturation));
    }

    private SaturationTable Saturation => _tables.Saturation;

    /// <param name="a">One property.</param>
    /// <param name="b">The other one. It comes later in the enumeration <see cref="Property"/>.</param>
    /// <param name="imposedPhase">The phase, only when it is known.</param>
    public TableCondition Solve(KnownProperty a, KnownProperty b, Phase? imposedPhase) => (a.Property, b.Property) switch
    {
        (Property.Temperature, Property.Pressure) => FromTemperatureAndPressure(a.Value, b.Value, imposedPhase),

        (Property.Temperature or Property.Pressure, Property.MolarQuality) => FromQuality(a, b.Value),

        (Property.Pressure, Property.MolarEnthalpy
            or Property.MolarDensity
            or Property.MolarEntropy
            or Property.MolarInternalEnergy) => FromPressure(a.Value, b, imposedPhase),

        (Property.Temperature, Property.MolarDensity or Property.MolarEntropy) =>
            FromTemperature(a.Value, b, imposedPhase),

        _ => throw new UnsupportedInputException(
            $"Tables cannot be searched for {a.Property} and {b.Property}. Possible are the pressure with temperature, density, "
            + $"enthalpy, entropy, internal energy or vapour quality, and the temperature with density, entropy or vapour "
            + $"quality."),
    };

    // ---- One way for each kind of input. ----

    private UniformCondition FromTemperatureAndPressure(double temperature, double pressure, Phase? imposedPhase)
    {
        if (imposedPhase == Phase.TwoPhase)
        {
            throw new UnsupportedInputException(
                "Pressure and temperature do not determine a mixture of liquid and vapour. Give the vapour quality together with "
                + "one of them.");
        }

        InterpolatedTable table = _ofTemperature.Value;
        ThrowIfOutside(table.Columns, Property.Temperature, temperature);
        ThrowIfOutside(table.Rows, Property.Pressure, pressure);
        FluidSide side = FluidSide.Any;
        if (pressure < _tables.Limits.CriticalPressure && Saturation.Contains(Property.Pressure, pressure))
        {
            double boiling = Saturation.Liquid.At(pressure, Property.Temperature);
            double condensing = Saturation.Vapour.At(pressure, Property.Temperature);
            FluidSide? imposedSide = SideOf(imposedPhase);
            if (imposedSide is null && temperature >= boiling && temperature <= condensing)
            {
                throw new AmbiguousStateException(
                    $"The fluid boils at {temperature} K and {pressure} Pa. These two values do not tell how much of it is liquid. "
                    + $"Use the vapour quality instead of one of them.");
            }

            side = imposedSide ?? (temperature < boiling ? FluidSide.Liquid : FluidSide.Gas);
        }

        return CheckedCondition(table, table.Positions.At(temperature, pressure, side) ?? throw NotInTable(), side);
    }

    private SaturatedCondition FromQuality(KnownProperty known, double quality)
    {
        if (!Saturation.Contains(known.Property, known.Value))
        {
            double[] range = Saturation.Vapour[known.Property];
            throw new OutOfRangeException(
                $"There is no saturated state with a {known.Property} of {known.Value}. The table extends from {range[0]} to "
                + $"{range[^1]}.");
        }

        return known.Property == Property.Pressure
            ? Boiling(known.Value, quality)
            : new SaturatedCondition(known.Value, Saturation.PressureAt(known.Value, quality), quality);
    }

    private TableCondition FromPressure(double pressure, KnownProperty other, Phase? imposedPhase)
    {
        InterpolatedTable table = _ofEnthalpy.Value;
        ThrowIfOutside(table.Rows, Property.Pressure, pressure);
        (double? quality, FluidSide side) = Locate(Property.Pressure, pressure, other, imposedPhase);
        if (quality is { } known)
        {
            return Boiling(pressure, known);
        }

        bool mayBeBeyondCurve = side == FluidSide.Any || imposedPhase is not null;
        if (side != FluidSide.Liquid && IsBeyondHighestEnthalpy(pressure, other, side))
        {
            return FromPressureAndTableOfTemperature(pressure, other, side, mayBeBeyondCurve) ?? throw TooHot(pressure, other);
        }

        if (other.Property == Property.MolarEnthalpy)
        {
            ThrowIfOutside(table.Columns, Property.MolarEnthalpy, other.Value);
        }

        GridPoint? point = other.Property == Property.MolarEnthalpy
            ? table.Positions.At(other.Value, pressure, side)
            : PlaceFromPressure(table, pressure, other, side, mayBeBeyondCurve);
        if (point is not { } found)
        {
            return side == FluidSide.Liquid
                && FromPressureAndTableOfTemperature(pressure, other, side, mayBeBeyondCurve) is { } coldLiquid
                    ? coldLiquid
                    : throw NotInTable();
        }

        double temperature = table.Value(Property.Temperature, found);
        bool isChecked = other.Property == Property.MolarEnthalpy || mayBeBeyondCurve;
        return isChecked || !_check.Value.IsFarBeyondBoiling(temperature, pressure, side)
            ? new UniformCondition(table, found, side)
            : throw DoesNotFitCurve(side, temperature, pressure, "Use a finer grid.");
    }

    /// <summary>
    /// Whether a gas is hotter than the last column of the table of enthalpy. The table of temperature can reach farther: some cubic
    /// equations have a heat capacity that becomes negative before the highest temperature. The enthalpy there, where the columns
    /// end, is then lower than that of many colder states.
    /// </summary>
    private bool IsBeyondHighestEnthalpy(double pressure, KnownProperty other, FluidSide side)
    {
        InterpolatedTable table = _ofEnthalpy.Value;
        if (table.Positions.At(table.Columns.Maximum, pressure, side) is not { } last)
        {
            return false;
        }

        double difference = other.Value - table.Value(other.Property, last);
        return other.Property == Property.MolarDensity ? difference < 0 : difference > 0;
    }

    private GridPoint? PlaceFromPressure(
        InterpolatedTable table, double pressure, KnownProperty other, FluidSide side, bool mayBeBeyondCurve)
    {
        double? onCurve = side == FluidSide.Any ? null : _check.Value.PhaseOn(side).At(pressure, table.Variable);
        return table.Search.InRow(other.Property, other.Value, pressure, side, onCurve, mayBeBeyondCurve);
    }

    /// <summary>
    /// Finds a state from its pressure in the table of temperature. It is less exact than the table of enthalpy beside the saturation
    /// curve, but it has points where the other one has none: hot gases, and the coldest liquids of some fluids.
    /// </summary>
    private UniformCondition? FromPressureAndTableOfTemperature(
        double pressure, KnownProperty other, FluidSide side, bool mayBeBeyondCurve)
    {
        InterpolatedTable table = _ofTemperature.Value;
        return PlaceFromPressure(table, pressure, other, side, mayBeBeyondCurve) is { } point
            && (mayBeBeyondCurve || !_check.Value.IsFarBeyondBoiling(point.X, pressure, side))
                ? new UniformCondition(table, point, side)
                : null;
    }

    private TableCondition FromTemperature(double temperature, KnownProperty other, Phase? imposedPhase)
    {
        InterpolatedTable table = _ofTemperature.Value;
        ThrowIfOutside(table.Columns, Property.Temperature, temperature);
        (double? quality, FluidSide side) = Locate(Property.Temperature, temperature, other, imposedPhase);
        if (quality is { } known)
        {
            return new SaturatedCondition(temperature, Saturation.PressureAt(temperature, known), known);
        }

        if (side == FluidSide.Gas)
        {
            ThrowIfThinnerThanTable(table, temperature, other);
        }

        double? onCurve = side == FluidSide.Any ? null : _check.Value.PhaseOn(side).PressureAt(temperature);
        if ((PlaceFromTemperature(table, temperature, other, side, onCurve) ?? ThinnestGas(table, temperature, other, side))
            is not { } point)
        {
            return side == FluidSide.Liquid && imposedPhase is null && HasValueOfBoilingLiquid(temperature, other)
                ? new SaturatedCondition(temperature, Saturation.Liquid.PressureAt(temperature), 0)
                : throw NotInTable();
        }

        if (side != FluidSide.Any && imposedPhase is null && !_check.Value.Fits(table, point, side, other.Property))
        {
            point = PlaceOnRightSideOfCurve(table, temperature, other, side) ?? throw DoesNotFitCurve(
                side, temperature, point.Y, "Use a finer grid, or the pressure instead of the temperature.");
        }

        return CheckedCondition(table, point, side);
    }

    // ---- The steps of the search at a known temperature. ----

    /// <summary>
    /// Refuses a gas whose pressure is lower than all those in the table.
    /// </summary>
    private static void ThrowIfThinnerThanTable(InterpolatedTable table, double temperature, KnownProperty other)
    {
        double lowest = table.Rows.Minimum;
        if (table.Positions.At(temperature, lowest, FluidSide.Gas) is { } thinnest
            && SaturationCheck.IsThinnerThanTable(other, table.Value(other.Property, thinnest)))
        {
            throw new OutOfRangeException(
                $"A gas with a {other.Property} of {other.Value} at {temperature} K has a lower pressure than all states in the "
                + $"table, which begins at {lowest} Pa.");
        }
    }

    /// <summary>
    /// Returns a gas at the lowest pressure of the table if it is the wanted one, except for the usual error of a table. Its exact
    /// pressure would then be a little lower, which is outside the table. Returns null for every other fluid.
    /// </summary>
    private static GridPoint? ThinnestGas(InterpolatedTable table, double temperature, KnownProperty other, FluidSide side) =>
        side == FluidSide.Gas
        && table.Positions.At(temperature, table.Rows.Minimum, side) is { } thinnest
        && SaturationCheck.IsAlmostThinnest(other, table.Value(other.Property, thinnest))
            ? thinnest
            : null;

    /// <summary>
    /// Returns where the property has the wanted value. A liquid that would boil there is returned at its boiling pressure, if
    /// the property fits there as well.
    /// </summary>
    private GridPoint? PlaceFromTemperature(
        InterpolatedTable table, double temperature, KnownProperty other, FluidSide side, double? onCurve)
    {
        GridPoint? point = table.Search.InColumn(other.Property, other.Value, temperature, side, onCurve, _ => true);
        bool isBoilingLiquid = side == FluidSide.Liquid && !(point?.Y >= Saturation.Liquid.PressureAt(temperature));
        return isBoilingLiquid ? PlaceOfAlmostBoiling(table, temperature, other) ?? point : point;
    }

    /// <summary>
    /// Returns the state of a liquid at the pressure at which it boils, or null if it does not have the wanted property there.
    /// </summary>
    /// <remarks>
    /// Density and entropy of a cold liquid hardly depend on pressure. If it is about to boil, the small error of the
    /// interpolated value corresponds to more than its whole pressure. Then no pressure in the table gives exactly the wanted
    /// value, or only one at which the liquid would long have evaporated.
    /// </remarks>
    private GridPoint? PlaceOfAlmostBoiling(InterpolatedTable table, double temperature, KnownProperty other)
    {
        GridPoint? point = table.Positions.At(temperature, Saturation.Liquid.PressureAt(temperature), FluidSide.Liquid);
        return point is not null
            && IsWithinErrorOfTable(other, table.Value(other.Property, point.Value))
                ? point
                : null;
    }

    /// <summary>
    /// Whether a liquid is the boiling one, as far as the tables can tell. The grid may have no usable points beside the saturation
    /// curve, but the table of the curve itself has this state.
    /// </summary>
    private bool HasValueOfBoilingLiquid(double temperature, KnownProperty other) => IsWithinErrorOfTable(
        other, Saturation.Liquid.At(Saturation.Liquid.PressureAt(temperature), other.Property));

    /// <summary>Whether the density or entropy of a liquid is the given one, except for the usual error of a table.</summary>
    private static bool IsWithinErrorOfTable(KnownProperty given, double value)
    {
        const double EntropyErrorOfTable = 1e-3; // In J/(mol·K).
        double tolerance = given.Property == Property.MolarEntropy
            ? EntropyErrorOfTable
            : SaturationTable.ErrorOfLiquidDensity * given.Value;
        return Math.Abs(value - given.Value) < tolerance;
    }

    /// <summary>
    /// Looks for a state again that seemed to be beyond the saturation curve. So it must be close to it, and another formula may
    /// have it on the right side.
    /// </summary>
    private GridPoint? PlaceOnRightSideOfCurve(
        InterpolatedTable table, double temperature, KnownProperty other, FluidSide side)
    {
        double saturated = _check.Value.PhaseOn(side).PressureAt(temperature);
        return table.Search.InColumn(
            other.Property,
            other.Value,
            temperature,
            side,
            saturatedY: null,
            state => Math.Abs(state.Y / saturated - 1) <= SaturationCheck.LargestErrorBeyondCurve
                && _check.Value.Fits(table, state, side, other.Property));
    }

    // ---- Does the fluid boil? ----

    private SaturatedCondition Boiling(double pressure, double quality) =>
        new(Saturation.Value(Property.Temperature, pressure, quality), pressure, quality);

    /// <summary>
    /// Returns the vapour quality of a fluid with two phases, or the side of the saturation curve on which a single phase lies.
    /// </summary>
    private (double? Quality, FluidSide Side) Locate(
        Property known, double at, KnownProperty other, Phase? imposedPhase)
    {
        double critical = known == Property.Pressure
            ? _tables.Limits.CriticalPressure
            : _tables.Limits.CriticalTemperature;
        if (at >= critical || !Saturation.Contains(known, at))
        {
            return (null, known == Property.Temperature && IsColderThanVapour(at, other) ? FluidSide.Liquid : FluidSide.Any);
        }

        (double? quality, FluidSide side) = Saturation.Locate(known, at, other.Property, other.Value);
        return quality is not null && SideOf(imposedPhase) is { } imposedSide
            ? (null, imposedSide) // A superheated liquid or a supercooled gas.
            : (quality, side);
    }

    /// <summary>
    /// Whether a fluid is a liquid at a temperature at which the table has a boiling liquid but no vapour. The saturated vapour of a
    /// blend has a lower pressure than the liquid. So the pressure at which the table begins belongs to a warmer vapour.
    /// </summary>
    private bool IsColderThanVapour(double temperature, KnownProperty other)
    {
        if (temperature < Saturation.Liquid.Temperatures[0] || temperature >= Saturation.Vapour.Temperatures[0])
        {
            return false;
        }

        double boiling = Saturation.Liquid.At(Saturation.Liquid.PressureAt(temperature), other.Property);
        bool isCompressed = other.Property == Property.MolarDensity ? other.Value > boiling : other.Value < boiling;
        return isCompressed || HasValueOfBoilingLiquid(temperature, other);
    }

    /// <summary>
    /// An imposed liquid or gas may exist beyond the saturation curve. Every other phase is determined by the state itself.
    /// </summary>
    private static FluidSide? SideOf(Phase? imposedPhase) => imposedPhase switch
    {
        Phase.Liquid => FluidSide.Liquid,
        Phase.Gas or Phase.SupercriticalGas => FluidSide.Gas,
        _ => null,
    };

    // ---- Refusals. ----

    /// <summary>
    /// Refuses a state with the density of the other phase. The formula of a neighbouring cell can lead there, if the state is
    /// close to the critical point or far beyond the saturation curve.
    /// </summary>
    private UniformCondition CheckedCondition(InterpolatedTable table, GridPoint point, FluidSide side)
    {
        double density = table.Value(Property.MolarDensity, point);
        if (density > 0 && _tables.Limits.IsOnSide(density, side))
        {
            return new UniformCondition(table, point, side);
        }

        throw side == FluidSide.Any ? NotInTable() : new SolutionNotFoundException(
            $"The table gives no density of a {NameOf(side)} at {point.X} K and {point.Y} Pa. The state is too close to the "
            + $"critical point, or too far beyond the saturation curve.");
    }

    private static void ThrowIfOutside(GridAxis axis, Property property, double value)
    {
        if (!axis.Contains(value))
        {
            throw new OutOfRangeException(
                $"The value {value} for {property} is outside the table, which extends from {axis.Minimum} to {axis.Maximum}.");
        }
    }

    private static SolutionNotFoundException DoesNotFitCurve(
        FluidSide side, double temperature, double pressure, string advice) => new(
        $"The table finds a {NameOf(side)} at {temperature} K and {pressure} Pa, but that does not fit the saturation curve. The "
        + $"points of the table are too far apart here. {advice}");

    private OutOfRangeException TooHot(double pressure, KnownProperty other) => new(
        $"A fluid with a {other.Property} of {other.Value} at {pressure} Pa is hotter than all states in the tables, which end at "
        + $"{_ofTemperature.Value.Columns.Maximum} K.");

    private static string NameOf(FluidSide side) => side == FluidSide.Liquid ? "liquid" : "gas";

    private static FluidPropertyException NotInTable() => new OutOfRangeException(
        "The table has no values for such a state. It may be too close to the saturation curve for the distance of the points, "
        + "beyond the range of the equation, or frozen. A finer grid can help.");
}
