using CoolPropSharp.Tables.Surfaces;

namespace CoolPropSharp;

/// <summary>A fluid at one condition, interpolated in tables.</summary>
/// <remarks>
/// <para>
/// A property is interpolated each time it is asked for. The two properties that the state was created from are
/// returned as they were given.
/// </para>
/// <para>Create a state with <see cref="SurfaceModel.StateAt"/>.</para>
/// </remarks>
public sealed class SurfaceState : FluidState
{
    private readonly SurfaceModel _model;
    private readonly ISurfaceProperties _properties;

    internal SurfaceState(SurfaceModel model, ISurfaceProperties properties)
    {
        _model = model;
        _properties = properties;
    }

    /// <inheritdoc/>
    public override SurfaceModel Model => _model;

    /// <inheritdoc/>
    public override double Temperature => _properties.Temperature;

    /// <inheritdoc/>
    public override double Pressure => _properties.Pressure;

    /// <inheritdoc/>
    public override double MolarDensity => _properties.Density / _model.MolarMass;

    /// <inheritdoc/>
    public override double MassDensity => _properties.Density;

    /// <inheritdoc/>
    public override double? VapourQuality => _properties.Quality;

    /// <inheritdoc/>
    public override Phase Phase => _properties.Phase;

    /// <summary>
    /// Whether the state is so close to the critical point that it was calculated by a model and not interpolated. It
    /// then has all properties of this model.
    /// </summary>
    public bool IsFromModel => _properties is ModelProperties;

    /// <inheritdoc/>
    public override double this[Property property] => property switch
    {
        Property.Temperature => Temperature,
        Property.Pressure => Pressure,
        Property.MassDensity => MassDensity,
        Property.MolarQuality or Property.MassQuality => VapourQuality ?? throw new PropertyNotAvailableException(
            $"The fluid is {Phase}, so it has no vapour quality."),
        Property.Phase => (double)Phase,
        _ when property.IsConstantOfFluid() => _model.Constant(property),
        _ when MolarBasis.OfMolar(property, _model.MolarMass) is var (mass, factor) && mass != property =>
            this[mass] / factor,
        Property.KinematicViscosity when !IsFromModel => this[Property.Viscosity] / MassDensity,
        _ => _properties[property],
    };
}
