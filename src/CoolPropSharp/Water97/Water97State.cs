using CoolPropSharp.Water97;

namespace CoolPropSharp;

/// <summary>Water or steam at one condition, calculated with the industrial formulation of 1997.</summary>
/// <remarks>
/// <para>
/// A mixture of liquid and vapour has a density, an enthalpy, an entropy and an internal energy. Asking for its heat
/// capacities, speed of sound, viscosity or conductivity is an error. At a vapour quality of 0 or 1 all properties are
/// those of the saturated phase.
/// </para>
/// <para>Create a state with <see cref="Water97Model.StateAt"/>.</para>
/// </remarks>
public sealed class Water97State : FluidState
{
    private readonly Water97Model _model;
    private readonly WaterCondition _condition;

    internal Water97State(Water97Model model, WaterCondition condition)
    {
        _model = model;
        _condition = condition;
    }

    /// <inheritdoc/>
    public override FluidModel Model => _model;

    /// <inheritdoc/>
    public override double Temperature => _condition.Temperature;

    /// <inheritdoc/>
    public override double Pressure => _condition.Pressure;

    /// <inheritdoc/>
    public override double MolarDensity => Density / _model.MolarMass;

    /// <inheritdoc/>
    public override double? VapourQuality => _condition.Boiling?.Quality;

    /// <inheritdoc/>
    public override Phase Phase => _condition.Phase;

    /// <inheritdoc/>
    public override double this[Property property] => property switch
    {
        Property.Temperature => Temperature,
        Property.Pressure => Pressure,
        Property.MolarQuality or Property.MassQuality => VapourQuality ?? throw new PropertyNotAvailableException(
            $"The fluid is {Phase}, so it has no vapour quality."),
        Property.Phase => (double)Phase,

        Property.MassDensity => Density,
        Property.MassEnthalpy => _condition.Enthalpy,
        Property.MassEntropy => _condition.Entropy,
        Property.MassInternalEnergy => InternalEnergy,

        Property.MassIsobaricHeatCapacity => OnePhase(property).IsobaricHeatCapacity,
        Property.MassIsochoricHeatCapacity => OnePhase(property).IsochoricHeatCapacity,
        Property.SpeedOfSound => RequireFinite(property, OnePhase(property).SpeedOfSound),

        Property.Viscosity => ViscosityOf(OnePhase(property)),
        Property.ThermalConductivity => IndustrialTransport.Conductivity(OnePhase(property)),
        Property.PrandtlNumber => PrandtlNumberOf(OnePhase(property)),
        Property.SurfaceTension => SurfaceTension,
        Property.MassHeatOfVaporisation or Property.MassHeatOfVaporisationAtConstantTemperature => HeatOfVaporisation,

        _ when property.IsConstantOfFluid() => _model.Constant(property),
        _ when CombinedProperties.Find(this, property) is { } value => value,
        _ when MolarBasis.OfMolar(property, _model.MolarMass) is var (mass, factor) && mass != property =>
            this[mass] / factor,
        _ => throw new PropertyNotAvailableException(
            $"The industrial formulation of water does not provide {property}. The scientific equation of state, "
            + $"\"HEOS::Water\", does."),
    };

    /// <summary>In kg/m³.</summary>
    private double Density => _condition.Uniform?.Density ?? _condition.Boiling!.Density;

    private double InternalEnergy =>
        _condition.Uniform?.InternalEnergy ?? _condition.Boiling!.Total(water => water.InternalEnergy);

    private double SurfaceTension => Phase == Phase.TwoPhase
        ? SaturationLine.SurfaceTensionAt(Temperature)
        : throw new PropertyNotAvailableException(
            $"The surface tension belongs to the surface between liquid and vapour, but the fluid is {Phase}. Create "
            + $"the state from the vapour quality and the pressure or temperature.");

    private double HeatOfVaporisation => _condition.Boiling is { } boiling
        ? boiling.Vapour.Enthalpy - boiling.Liquid.Enthalpy
        : throw new PropertyNotAvailableException(
            $"The heat of vaporisation needs a saturated state, but the fluid is {Phase}. Create the state with a vapour quality as "
            + $"input.");

    private static double ViscosityOf(UniformWater water) =>
        IndustrialTransport.Viscosity(water.Temperature, water.Density);

    private static double PrandtlNumberOf(UniformWater water) =>
        ViscosityOf(water) * water.IsobaricHeatCapacity / IndustrialTransport.Conductivity(water);

    private UniformWater OnePhase(Property property) => _condition.Uniform
        ?? throw new PropertyNotAvailableException(
            $"{property} is not defined for a mixture of liquid and vapour (vapour quality {VapourQuality}). Use the "
            + $"saturated liquid with quality 0 or the saturated vapour with quality 1.");

    /// <summary>At the critical point the speed of sound cannot be calculated.</summary>
    private double RequireFinite(Property property, double value) => double.IsFinite(value)
        ? value
        : throw new PropertyNotAvailableException(
            $"The property {property} has no finite value at {Temperature} K and {Pressure} Pa.");
}
