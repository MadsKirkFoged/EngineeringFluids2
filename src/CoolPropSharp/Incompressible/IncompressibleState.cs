using CoolPropSharp.Helmholtz;
using CoolPropSharp.Incompressible;

namespace CoolPropSharp;

/// <summary>An incompressible liquid at one temperature and pressure.</summary>
/// <remarks>
/// There are no molar quantities, no speed of sound and no Gibbs energy. Create a state with
/// <see cref="IncompressibleModel.StateAt"/>.
/// </remarks>
public sealed class IncompressibleState : FluidState
{
    private readonly IncompressibleModel _model;
    private readonly LiquidEquations _equations;
    private readonly bool _isSaturated;

    internal IncompressibleState(
        IncompressibleModel model, LiquidEquations equations, double temperature, double pressure, bool isSaturated)
    {
        _model = model;
        _equations = equations;
        _isSaturated = isSaturated;
        Temperature = temperature;
        Pressure = pressure;
    }

    /// <inheritdoc/>
    public override FluidModel Model => _model;

    /// <inheritdoc/>
    public override double Temperature { get; }

    /// <inheritdoc/>
    public override double Pressure { get; }

    /// <inheritdoc/>
    public override double MassDensity => _equations.Caloric.DensityAt(Temperature);

    /// <summary>Not available, because the molar mass is not known. Use <see cref="MassDensity"/>.</summary>
    /// <exception cref="PropertyNotAvailableException">Always.</exception>
    public override double MolarDensity => throw NotAvailable(Property.MolarDensity);

    /// <summary>
    /// 0 for a state that was created from temperature and quality, so that the pressure is the vapour pressure, and
    /// null for every other state.
    /// </summary>
    public override double? VapourQuality => _isSaturated ? 0 : null;

    /// <summary>Always liquid.</summary>
    public override Phase Phase => Phase.Liquid;

    /// <inheritdoc/>
    public override double this[Property property] => property switch
    {
        Property.Temperature => Temperature,
        Property.Pressure => Pressure,
        Property.MassDensity => MassDensity,
        Property.Phase => (double)Phase,
        Property.MassEnthalpy => _equations.Caloric.EnthalpyAt(Temperature, Pressure),
        Property.MassEntropy => _equations.Caloric.EntropyAt(Temperature, Pressure),
        Property.MassInternalEnergy => MassEnthalpy - Pressure / MassDensity,

        // The density does not depend on the pressure, so the model makes no difference between these two.
        Property.MassIsobaricHeatCapacity or Property.MassIsochoricHeatCapacity =>
            _equations.Caloric.HeatCapacityAt(Temperature),

        Property.Viscosity => Evaluate(_equations.Viscosity, property),
        Property.ThermalConductivity => Evaluate(_equations.ThermalConductivity, property),
        Property.PrandtlNumber => MassIsobaricHeatCapacity * Viscosity / ThermalConductivity,
        Property.KinematicViscosity => Viscosity / MassDensity,
        Property.ThermalDiffusivity => ThermalConductivity / (MassDensity * MassIsobaricHeatCapacity),
        Property.MolarQuality => VapourQuality ?? throw new PropertyNotAvailableException(
            $"{_model} is a liquid that does not boil, so it has no vapour quality."),
        _ when property.IsConstantOfFluid() => _model.Constant(property),
        _ => throw NotAvailable(property),
    };

    /// <summary>
    /// Returns a partial derivative that contains three different properties out of temperature, pressure, density,
    /// enthalpy and entropy, all per kilogram.
    /// </summary>
    /// <remarks>
    /// At constant pressure the heat capacity is used, as in the original: (dh/dT) = c and (ds/dT) = c/T. The enthalpy
    /// itself rises a little more slowly at high pressure, see 07-A10.5 in docs/DIFFERENCES.md. All other derivatives
    /// are exact: they agree with differences between two neighbouring states.
    /// </remarks>
    /// <param name="of">The property that changes.</param>
    /// <param name="withRespectTo">The property that is varied.</param>
    /// <param name="heldConstant">The property that stays the same.</param>
    /// <exception cref="PropertyNotAvailableException">There is no such derivative.</exception>
    public override double PartialDerivative(Property of, Property withRespectTo, Property heldConstant)
    {
        double derivative = heldConstant == Property.Pressure
            ? HeatingSlope(of) / HeatingSlope(withRespectTo)
            : Gradient.Derivative(GradientOf(of), GradientOf(withRespectTo), GradientOf(heldConstant));

        bool areDifferent = of != withRespectTo && of != heldConstant && withRespectTo != heldConstant;
        return areDifferent && double.IsFinite(derivative)
            ? derivative
            : throw new PropertyNotAvailableException(
                $"The derivative of {of} with respect to {withRespectTo} at constant {heldConstant} does not exist for "
                + $"an incompressible liquid.");
    }

    /// <summary>Change of a property with temperature at constant pressure, according to the heat capacity.</summary>
    private double HeatingSlope(Property property) => property switch
    {
        Property.MassEnthalpy => MassIsobaricHeatCapacity,
        Property.MassEntropy => MassIsobaricHeatCapacity / Temperature,
        _ => GradientOf(property).X,
    };

    /// <summary>Change of a property with temperature (X) and with pressure (Y).</summary>
    private Gradient GradientOf(Property property)
    {
        CaloricCurves caloric = _equations.Caloric;
        return property switch
        {
            Property.Temperature => new Gradient(1, 0),
            Property.Pressure => new Gradient(0, 1),
            Property.MassDensity => new Gradient(caloric.DensitySlopeAt(Temperature), 0),
            Property.MassEnthalpy => new Gradient(
                caloric.EnthalpySlopeAt(Temperature, Pressure), caloric.EnthalpyPerPressureAt(Temperature)),
            Property.MassEntropy => new Gradient(
                caloric.EntropySlopeAt(Temperature, Pressure), caloric.EntropyPerPressureAt(Temperature)),
            _ => throw new PropertyNotAvailableException(
                $"An incompressible liquid has no derivatives with {property}. They can contain temperature, pressure, "
                + $"mass density, specific enthalpy and specific entropy."),
        };
    }

    private double Evaluate(Func<double, double>? curve, Property property)
    {
        double value = curve?.Invoke(Temperature)
            ?? throw new PropertyNotAvailableException($"The value {property} is not known for {_model.Name}.");

        // Some fits fail at an end of their range. A viscosity or a conductivity that is not positive cannot be true.
        return value > 0 && double.IsFinite(value)
            ? value
            : throw new PropertyNotAvailableException(
                $"The fit for {property} of {_model} has no possible value at {Temperature} K.");
    }

    private PropertyNotAvailableException NotAvailable(Property property) => new(
        $"The model of the incompressible liquid {_model.Name} does not provide {property}. It has density, enthalpy, "
        + $"entropy, internal energy and heat capacity per kilogram, viscosity and thermal conductivity.");
}
