namespace CoolPropSharp;

/// <summary>A fluid at one condition, with properties that are interpolated in tables.</summary>
/// <remarks>
/// <para>
/// There are fewer properties than in a <see cref="PureFluidState"/>: temperature, pressure, density, enthalpy, entropy,
/// internal energy, vapour quality, heat capacities, speed of sound, compressibility and expansion coefficients, viscosity,
/// thermal conductivity, surface tension, heat of vaporisation, and simple combinations such as the Prandtl number and the kinematic
/// viscosity. For others create a state with
/// <see cref="GridTableModel.Source"/>.
/// </para>
/// <para>Create a state with <see cref="GridTableModel.StateAt"/>.</para>
/// </remarks>
public abstract class GridTableState : FluidState
{
    private readonly GridTableModel _model;

    private protected GridTableState(GridTableModel model) => _model = model;

    /// <inheritdoc/>
    public override GridTableModel Model => _model;

    /// <inheritdoc/>
    public override double this[Property property] => property switch
    {
        Property.Temperature => Temperature,
        Property.Pressure => Pressure,
        Property.MolarDensity => MolarDensity,
        Property.MassDensity => MassDensity,
        Property.Phase => (double)Phase,
        Property.MolarQuality or Property.MassQuality => VapourQuality ?? throw new PropertyNotAvailableException(
            $"The fluid is {Phase}, so it has no vapour quality."),
        Property.IdealGasMolarIsobaricHeatCapacity or Property.IdealGasMassIsobaricHeatCapacity =>
            IdealGasHeatCapacity(property),
        Property.PrandtlNumber => this[Property.MassIsobaricHeatCapacity] * Viscosity / ThermalConductivity,
        _ when property.IsConstantOfFluid() => _model.Constant(property),
        _ when CombinedProperties.Find(this, property) is { } value => value,
        _ => RequireFinite(property, ValueOf(property)),
    };

    /// <summary>
    /// Returns a property that depends on the kind of state. It is NaN or infinite if the table has no value.
    /// </summary>
    private protected abstract double ValueOfMolar(Property property);

    /// <summary>The error for a property that tables do not contain.</summary>
    private protected static PropertyNotAvailableException NotInTables(Property property) => new(
        $"The tables do not contain the property {property}. The model that they were calculated with may have it: see "
        + $"{nameof(GridTableModel)}.{nameof(GridTableModel.Source)}.");

    private double ValueOf(Property property)
    {
        (Property molar, double factor) = MolarBasis.Of(property, _model.MolarMass);
        return factor * ValueOfMolar(molar);
    }

    /// <summary>It depends on the temperature alone, so that of any thin gas is right.</summary>
    /// <remarks>The original returns the value at another temperature: see 09-T4 in docs/DIFFERENCES.md.</remarks>
    private double IdealGasHeatCapacity(Property property)
    {
        FluidState thinGas = _model.Source.StateAt(
            Property.Temperature, Temperature, Property.MolarDensity, PureFluids.FluidLimits.NearlyZeroDensity);
        return thinGas[property];
    }

    private double RequireFinite(Property property, double value) => double.IsFinite(value)
        ? value
        : throw new PropertyNotAvailableException(
            $"The property {property} is not known at {Temperature} K and {Pressure} Pa. Either there is no equation for it, or "
            + $"the state is too close to the critical point.");
}
