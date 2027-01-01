using CoolPropSharp.Mixtures.Aga8;

namespace CoolPropSharp;

/// <summary>A natural gas at one condition, calculated with the GROSS equation of AGA 8.</summary>
/// <remarks>
/// Create a state with <see cref="Aga8GrossModel.StateAt"/>. The equation gives only the density and what follows from it, so there
/// is no enthalpy, heat capacity or speed of sound.
/// </remarks>
public sealed class Aga8GrossState : FluidState
{
    private readonly Aga8GrossModel _model;
    private readonly GrossIsotherm _isotherm;

    /// <param name="model">The gas.</param>
    /// <param name="isotherm">The equation at the temperature of the state.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="density">In mol/m³, or null if it must be calculated.</param>
    internal Aga8GrossState(Aga8GrossModel model, GrossIsotherm isotherm, double pressure, double? density)
    {
        _model = model;
        _isotherm = isotherm;
        Pressure = pressure;
        MolarDensity = density ?? isotherm.DensityAt(pressure);
    }

    /// <inheritdoc/>
    public override FluidModel Model => _model;

    /// <inheritdoc/>
    public override double Temperature => _isotherm.Temperature;

    /// <inheritdoc/>
    public override double Pressure { get; }

    /// <inheritdoc/>
    public override double MolarDensity { get; }

    /// <summary>Always null, because the equation describes only gases.</summary>
    public override double? VapourQuality => null;

    /// <inheritdoc/>
    public override Phase Phase => Phase.Gas;

    /// <inheritdoc/>
    public override double this[Property property] => property switch
    {
        Property.Temperature => Temperature,
        Property.Pressure => Pressure,
        Property.Phase => (double)Phase,
        Property.MolarDensity => MolarDensity,
        Property.MassDensity => MassDensity,
        Property.CompressibilityFactor =>
            1 + (_isotherm.Second + _isotherm.Third * MolarDensity) * MolarDensity,
        Property.SecondVirialCoefficient => _isotherm.Second,
        Property.ThirdVirialCoefficient => _isotherm.Third,
        _ when property.IsConstantOfFluid() => _model.Constant(property),
        _ => throw new PropertyNotAvailableException(
            $"The GROSS equation of AGA 8 gives only the density, not {property}. Use the DETAIL equation or GERG-2008."),
    };
}
