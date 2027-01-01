namespace CoolPropSharp;

/// <summary>
/// The state of a fluid in balance with its environment. The exergy of any other state is the most work that can be gained while the
/// fluid is brought to this one.
/// </summary>
/// <remarks>
/// <code>
/// FluidModel steam = Fluid.Load("Water");
/// var environment = new DeadState(steam.StateAt(Property.Temperature, 298.15, Property.Pressure, 101_325));
/// double exergy = environment.MassFlowExergyOf(steam.StateAt(Property.Temperature, 800, Property.Pressure, 10e6));   // J/kg
/// </code>
/// <para>
/// Both kinds of exergy are zero in the dead state, and do not depend on the zero of enthalpy and entropy. They only contain what comes
/// from temperature and pressure. Kinetic and potential energy have to be added, and so has the chemical exergy, if the fluid can still
/// react or mix with the environment.
/// </para>
/// <para>
/// REFPROP has other definitions. According to its documentation, its flow exergy is h - T0·s, which differs from this one by a constant:
/// that of the dead state. Its exergy of a closed system is h - p0·v - T0·s. It begins with the enthalpy, where this class and most
/// textbooks have u + p0·v - T0·s, so the difference between both is not a constant.
/// </para>
/// </remarks>
public sealed class DeadState
{
    private readonly double _enthalpy;
    private readonly double _internalEnergy;
    private readonly double _entropy;
    private readonly double _volume;

    /// <param name="state">
    /// The fluid at the temperature and the pressure of the environment. It can also be a boiling fluid, with a vapour quality.
    /// </param>
    /// <exception cref="PropertyNotAvailableException">The model has no enthalpy, internal energy or entropy.</exception>
    public DeadState(FluidState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        State = state;
        _enthalpy = state.MassEnthalpy;
        _internalEnergy = state.MassInternalEnergy;
        _entropy = state.MassEntropy;
        _volume = 1 / state.MassDensity;
    }

    /// <summary>The state itself.</summary>
    public FluidState State { get; }

    /// <summary>
    /// Specific exergy of a flowing fluid in J/kg: h - h0 - T0·(s - s0). This is the most work that a turbine can deliver, if it exchanges
    /// heat only with the environment. It can be negative if the pressure is below that of the environment.
    /// </summary>
    /// <param name="state">A state of the same model.</param>
    /// <exception cref="ArgumentException">The state belongs to another model. See <see cref="MassClosedExergyOf"/>.</exception>
    /// <exception cref="PropertyNotAvailableException">The state has no enthalpy or entropy.</exception>
    public double MassFlowExergyOf(FluidState state)
    {
        ThrowIfOtherModel(state);
        return state.MassEnthalpy - _enthalpy - State.Temperature * (state.MassEntropy - _entropy);
    }

    /// <summary>
    /// Specific exergy of a fluid in a closed vessel in J/kg: u - u0 + p0·(v - v0) - T0·(s - s0). It is never negative for a stable
    /// state.
    /// </summary>
    /// <remarks>
    /// Enthalpies and entropies of different models cannot be subtracted: another fluid, another composition or another reference
    /// state has another zero. So the state must come from the same object as the dead state, not only from the same name. The liquid
    /// part of a boiling mixture has another composition than the mixture, and needs a dead state of its own.
    /// </remarks>
    /// <param name="state">A state of the same model.</param>
    /// <exception cref="ArgumentException">The state belongs to another model.</exception>
    /// <exception cref="PropertyNotAvailableException">The state has no internal energy or entropy.</exception>
    public double MassClosedExergyOf(FluidState state)
    {
        ThrowIfOtherModel(state);
        return state.MassInternalEnergy - _internalEnergy
            + State.Pressure * (1 / state.MassDensity - _volume)
            - State.Temperature * (state.MassEntropy - _entropy);
    }

    /// <summary>The same as <see cref="MassFlowExergyOf"/> in J/mol.</summary>
    /// <inheritdoc cref="MassFlowExergyOf"/>
    public double MolarFlowExergyOf(FluidState state) => MassFlowExergyOf(state) * State.Model.MolarMass;

    /// <summary>The same as <see cref="MassClosedExergyOf"/> in J/mol.</summary>
    /// <inheritdoc cref="MassClosedExergyOf"/>
    public double MolarClosedExergyOf(FluidState state) => MassClosedExergyOf(state) * State.Model.MolarMass;

    private void ThrowIfOtherModel(FluidState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!ReferenceEquals(state.Model, State.Model))
        {
            throw new ArgumentException(
                $"The state belongs to another model than the dead state: {state.Model.Name} instead of {State.Model.Name}. Enthalpy and "
                + $"entropy can have another zero there, even if the names are equal. Create both states with the same model object.",
                nameof(state));
        }
    }
}
