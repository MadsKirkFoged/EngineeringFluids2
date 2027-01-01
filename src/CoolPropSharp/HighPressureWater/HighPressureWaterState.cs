using CoolPropSharp.Water97;

namespace CoolPropSharp;

/// <summary>Liquid water at one condition, calculated with the model for high pressures.</summary>
/// <remarks>Create a state with <see cref="HighPressureWaterModel.StateAt"/>.</remarks>
public sealed class HighPressureWaterState : FluidState
{
    private readonly HighPressureWaterModel _model;
    private readonly UniformWater _water;

    internal HighPressureWaterState(HighPressureWaterModel model, UniformWater water)
    {
        _model = model;
        _water = water;
    }

    /// <inheritdoc/>
    public override FluidModel Model => _model;

    /// <inheritdoc/>
    public override double Temperature => _water.Temperature;

    /// <inheritdoc/>
    public override double Pressure => _water.Pressure;

    /// <inheritdoc/>
    public override double MolarDensity => _water.Density / _model.MolarMass;

    /// <summary>Always null, because the model describes only the liquid.</summary>
    public override double? VapourQuality => null;

    /// <inheritdoc/>
    public override Phase Phase => Phase.Liquid;

    /// <inheritdoc/>
    public override double this[Property property] => property switch
    {
        Property.Temperature => Temperature,
        Property.Pressure => Pressure,
        Property.Phase => (double)Phase,

        Property.MassDensity => _water.Density,
        Property.MassEnthalpy => _water.Enthalpy,
        Property.MassEntropy => _water.Entropy,
        Property.MassInternalEnergy => _water.InternalEnergy,
        Property.MassIsobaricHeatCapacity => _water.IsobaricHeatCapacity,
        Property.MassIsochoricHeatCapacity => _water.IsochoricHeatCapacity,
        Property.SpeedOfSound => _water.SpeedOfSound,

        _ when property.IsConstantOfFluid() => _model.Constant(property),
        _ when CombinedProperties.Find(this, property) is { } value => value,
        _ when MolarBasis.OfMolar(property, _model.MolarMass) is var (mass, factor) && mass != property =>
            this[mass] / factor,
        _ => throw new PropertyNotAvailableException(
            $"The high-pressure model of water does not provide {property}."),
    };
}
