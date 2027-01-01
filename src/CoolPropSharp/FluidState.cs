namespace CoolPropSharp;

/// <summary>
/// A fluid at one condition. A state never changes; a new condition is a new state.
/// </summary>
/// <remarks>
/// The members below are the everyday properties. Every other property is available through
/// <see cref="this[Property]"/>.
/// </remarks>
public abstract class FluidState
{
    /// <summary>The model that produced this state.</summary>
    public abstract FluidModel Model { get; }

    /// <summary>Temperature in K.</summary>
    public abstract double Temperature { get; }

    /// <summary>Pressure in Pa.</summary>
    public abstract double Pressure { get; }

    /// <summary>Density in mol/m³. In the two-phase region this is the density of the whole mixture.</summary>
    public abstract double MolarDensity { get; }

    /// <summary>
    /// Amount of vapour divided by total amount, in mol/mol, or null when the state is a single phase.
    /// </summary>
    public abstract double? VapourQuality { get; }

    /// <summary>The phase of the fluid.</summary>
    public abstract Phase Phase { get; }

    /// <summary>Returns any property in SI units.</summary>
    /// <exception cref="PropertyNotAvailableException">
    /// The model does not provide the property, or it has no meaning in this state.
    /// </exception>
    public abstract double this[Property property] { get; }

    /// <summary>
    /// Returns a partial derivative, for example that of enthalpy with respect to temperature at constant pressure.
    /// </summary>
    /// <param name="of">The property that changes.</param>
    /// <param name="withRespectTo">The property that is varied.</param>
    /// <param name="heldConstant">The property that stays the same.</param>
    /// <exception cref="PropertyNotAvailableException">The model does not provide this derivative.</exception>
    public virtual double PartialDerivative(Property of, Property withRespectTo, Property heldConstant) =>
        throw new PropertyNotAvailableException($"The model of '{Model.Name}' has no partial derivatives.");

    /// <summary>Returns the derivative of a partial derivative.</summary>
    /// <param name="of">The property that changes.</param>
    /// <param name="withRespectTo">The property that is varied in the first derivative.</param>
    /// <param name="heldConstant">The property that stays the same in the first derivative.</param>
    /// <param name="thenWithRespectTo">The property that is varied in the second derivative.</param>
    /// <param name="thenHeldConstant">The property that stays the same in the second derivative.</param>
    /// <exception cref="PropertyNotAvailableException">The model does not provide this derivative.</exception>
    public virtual double SecondPartialDerivative(
        Property of, Property withRespectTo, Property heldConstant,
        Property thenWithRespectTo, Property thenHeldConstant) =>
        throw new PropertyNotAvailableException($"The model of '{Model.Name}' has no second partial derivatives.");

    /// <summary>
    /// Returns a derivative along the saturation curve, for example the slope of the vapour pressure curve.
    /// </summary>
    /// <param name="of">The property that changes.</param>
    /// <param name="withRespectTo">The property that is varied: temperature or pressure.</param>
    /// <exception cref="PropertyNotAvailableException">
    /// The model does not provide this derivative, or the state is not on the saturation curve.
    /// </exception>
    public virtual double SaturationDerivative(Property of, Property withRespectTo) =>
        throw new PropertyNotAvailableException(
            $"The model of '{Model.Name}' has no derivatives along the saturation curve.");

    /// <summary>Density in kg/m³.</summary>
    public virtual double MassDensity => MolarDensity * Model.MolarMass;

    /// <summary>Specific enthalpy in J/kg.</summary>
    public double MassEnthalpy => this[Property.MassEnthalpy];

    /// <summary>Specific entropy in J/(kg·K).</summary>
    public double MassEntropy => this[Property.MassEntropy];

    /// <summary>Specific internal energy in J/kg.</summary>
    public double MassInternalEnergy => this[Property.MassInternalEnergy];

    /// <summary>Specific heat capacity at constant pressure in J/(kg·K).</summary>
    public double MassIsobaricHeatCapacity => this[Property.MassIsobaricHeatCapacity];

    /// <summary>Specific heat capacity at constant volume in J/(kg·K).</summary>
    public double MassIsochoricHeatCapacity => this[Property.MassIsochoricHeatCapacity];

    /// <summary>Speed of sound in m/s.</summary>
    public double SpeedOfSound => this[Property.SpeedOfSound];

    /// <summary>Dynamic viscosity in Pa·s.</summary>
    public double Viscosity => this[Property.Viscosity];

    /// <summary>Thermal conductivity in W/(m·K).</summary>
    public double ThermalConductivity => this[Property.ThermalConductivity];

    /// <summary>Kinematic viscosity in m²/s.</summary>
    public double KinematicViscosity => this[Property.KinematicViscosity];

    /// <summary>Thermal diffusivity in m²/s.</summary>
    public double ThermalDiffusivity => this[Property.ThermalDiffusivity];

    /// <summary>Heat capacity at constant pressure divided by that at constant volume.</summary>
    public double HeatCapacityRatio => this[Property.HeatCapacityRatio];

    /// <summary>Joule-Thomson coefficient in K/Pa: how much the temperature falls when the fluid is throttled.</summary>
    public double JouleThomsonCoefficient => this[Property.JouleThomsonCoefficient];

    /// <summary>
    /// Heat of vaporisation in J/kg at the pressure of the state, which must have a <see cref="VapourQuality"/>. See
    /// <see cref="Property.MolarHeatOfVaporisation"/> for mixtures.
    /// </summary>
    public double MassHeatOfVaporisation => this[Property.MassHeatOfVaporisation];

    /// <summary>Fluid, temperature, pressure and phase, for example "Water, 300 K, 100000 Pa, Liquid".</summary>
    public override string ToString() => InvariantText.Of($"{Model}, {Temperature:G8} K, {Pressure:G8} Pa, {Phase}")
        + (VapourQuality is { } quality ? InvariantText.Of($" with vapour quality {quality:G4}") : "");
}
