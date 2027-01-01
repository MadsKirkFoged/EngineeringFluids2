using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp;

/// <summary>A fluid or mixture with a cubic equation at one condition.</summary>
/// <remarks>
/// When liquid and vapour are both present, properties such as enthalpy and volume are those of both together. Heat
/// capacities, compressibilities and the speed of sound have no meaning there, and asking for them is an error. Ask
/// <see cref="Liquid"/> or <see cref="Vapour"/> for them. At a vapour quality of exactly 0 or 1 they are those of the
/// saturated phase.
/// </remarks>
public sealed class CubicState : MixtureState
{
    private readonly CubicModel _model;

    /// <summary>The same state, seen as that of any mixture. It knows nearly all properties.</summary>
    private readonly HelmholtzMixtureState _state;

    /// <summary>
    /// Liquid and vapour of a pure fluid, or null. Their composition does not change, so there are more derivatives than for a
    /// mixture.
    /// </summary>
    private readonly TwoPhaseProperties? _pureBoiling;

    internal CubicState(CubicModel model, MixtureFlashResult condition)
        : this(model, new HelmholtzMixtureState(model, model.Mixture, condition))
    {
        if (model.IsPure && condition.Boiling is { } boiling)
        {
            var phases = new SaturatedPhases(boiling.Liquid.Point, boiling.Vapour.Point);
            _pureBoiling = new TwoPhaseProperties(model.AtComposition.Equation, phases, boiling.Quality);
        }
    }

    private CubicState(CubicModel model, HelmholtzMixtureState state)
    {
        _model = model;
        _state = state;
        Liquid = StateOf(state.Liquid);
        Vapour = StateOf(state.Vapour);
    }

    /// <inheritdoc/>
    public override CubicModel Model => _model;

    /// <inheritdoc/>
    public override double Temperature => _state.Temperature;

    /// <inheritdoc/>
    public override double Pressure => _state.Pressure;

    /// <inheritdoc/>
    public override double MolarDensity => _state.MolarDensity;

    /// <inheritdoc/>
    public override double? VapourQuality => _state.VapourQuality;

    /// <inheritdoc/>
    public override Phase Phase => _state.Phase;

    /// <inheritdoc/>
    public override CubicState? Liquid { get; }

    /// <inheritdoc/>
    public override CubicState? Vapour { get; }

    /// <summary>Whether liquid and vapour of a pure fluid are both present. A saturated phase alone is uniform.</summary>
    private bool IsPureAndBoiling => _pureBoiling?.Quality is > 0 and < 1;

    /// <inheritdoc/>
    public override double this[Property property]
    {
        get
        {
            _model.ThrowIfIdealGasIsNeeded(property);
            return property switch
            {
                Property.MolarIsochoricHeatCapacity when IsPureAndBoiling =>
                    PartialDerivative(Property.MolarInternalEnergy, Property.Temperature, Property.MolarDensity),
                Property.MassIsochoricHeatCapacity when IsPureAndBoiling =>
                    PartialDerivative(Property.MassInternalEnergy, Property.Temperature, Property.MolarDensity),

                // On the single curve of a pure fluid, the slope does not depend on the quality.
                Property.SaturationPressureSlope when _pureBoiling is not null => 1 / _pureBoiling.SlopeOfTemperature,
                _ => _state[property],
            };
        }
    }

    /// <inheritdoc/>
    public override double FugacityOf(int component) => _state.FugacityOf(component);

    /// <inheritdoc/>
    public override double FugacityCoefficientOf(int component) => IsPureAndBoiling
        ? Liquid!.FugacityCoefficientOf(component)
        : _state.FugacityCoefficientOf(component);

    /// <inheritdoc/>
    public override double ChemicalPotentialOf(int component)
    {
        _model.ThrowIfIdealGasIsNeeded(Property.MolarGibbsEnergy);
        return _state.ChemicalPotentialOf(component);
    }

    /// <inheritdoc/>
    public override double TangentPlaneDistance(Composition other) => _state.TangentPlaneDistance(other);

    /// <summary>Returns a partial derivative at constant heldConstant.</summary>
    /// <remarks>
    /// For liquid and vapour of a pure fluid the phases stay in equilibrium. For those of a mixture there are no derivatives.
    /// </remarks>
    /// <inheritdoc/>
    public override double PartialDerivative(Property of, Property withRespectTo, Property heldConstant)
    {
        ThrowIfIdealGasIsNeeded(of, withRespectTo, heldConstant);
        return IsPureAndBoiling
            ? _pureBoiling!.PartialDerivative(of, withRespectTo, heldConstant)
            : _state.PartialDerivative(of, withRespectTo, heldConstant);
    }

    /// <inheritdoc/>
    public override double SecondPartialDerivative(
        Property of, Property withRespectTo, Property heldConstant,
        Property thenWithRespectTo, Property thenHeldConstant)
    {
        ThrowIfIdealGasIsNeeded(of, withRespectTo, heldConstant, thenWithRespectTo, thenHeldConstant);
        return IsPureAndBoiling
            ? throw new PropertyNotAvailableException("There are no second derivatives for a mixture of liquid and vapour.")
            : _state.SecondPartialDerivative(of, withRespectTo, heldConstant, thenWithRespectTo, thenHeldConstant);
    }

    /// <summary>
    /// Returns a derivative along the saturation curve at constant vapour quality, for example the slope of the vapour
    /// pressure curve. For a mixture, the quality must be 0 (bubble line) or 1 (dew line).
    /// </summary>
    /// <inheritdoc/>
    public override double SaturationDerivative(Property of, Property withRespectTo)
    {
        ThrowIfIdealGasIsNeeded(of);
        if (!_model.IsPure)
        {
            return _state.SaturationDerivative(of, withRespectTo);
        }

        TwoPhaseProperties boiling = _pureBoiling ?? throw new PropertyNotAvailableException(
            $"This property needs a saturated state, but the fluid is {Phase}. Create the state with a vapour quality as input.");
        double withPressure = boiling.Quality switch
        {
            0 => boiling.AlongSaturation(boiling.Liquid, of),
            1 => boiling.AlongSaturation(boiling.Vapour, of),
            _ => boiling.GradientOf(of).X,
        };
        return withRespectTo switch
        {
            Property.Pressure => withPressure,
            Property.Temperature => withPressure / boiling.SlopeOfTemperature,
            _ => throw new PropertyNotAvailableException(
                $"Along the saturation curve, a derivative is taken with respect to pressure or temperature, not "
                + $"{withRespectTo}."),
        };
    }

    private static CubicState? StateOf(MixtureState? phase) =>
        phase is HelmholtzMixtureState state ? new CubicState((CubicModel)state.Model, state) : null;

    private void ThrowIfIdealGasIsNeeded(params ReadOnlySpan<Property> properties)
    {
        foreach (Property property in properties)
        {
            _model.ThrowIfIdealGasIsNeeded(property);
        }
    }
}
