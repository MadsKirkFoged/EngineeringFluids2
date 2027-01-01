namespace CoolPropSharp;

/// <summary>A mixture at one condition, with the properties that only mixtures have.</summary>
/// <remarks>Components are counted from 0, in the order of <see cref="MixtureModel.Components"/>.</remarks>
public abstract class MixtureState : FluidState
{
    /// <summary>The model that produced this state. Its composition is that of both phases together.</summary>
    public abstract override MixtureModel Model { get; }

    /// <summary>
    /// The liquid part, saturated and as a state of its own, or null when the state is a single phase. The model of this
    /// state has the composition of the liquid. Of two phases, the one with the higher density in kg/m³ is the liquid.
    /// </summary>
    /// <remarks>
    /// It is a single phase, <see cref="Phase.Liquid"/>, and has no <see cref="FluidState.VapourQuality"/>. The vapour part
    /// is <see cref="Phase.Gas"/>.
    /// </remarks>
    public abstract MixtureState? Liquid { get; }

    /// <summary>The same for the vapour part.</summary>
    public abstract MixtureState? Vapour { get; }

    /// <summary>Fugacity of a component in Pa. It is the same in liquid and vapour.</summary>
    /// <param name="component">Index of the component.</param>
    /// <exception cref="ArgumentOutOfRangeException">The mixture has no component with this index.</exception>
    /// <exception cref="PropertyNotAvailableException">The model does not provide it.</exception>
    public abstract double FugacityOf(int component);

    /// <summary>Fugacity of a component, divided by its mole fraction and the pressure.</summary>
    /// <param name="component">Index of the component.</param>
    /// <exception cref="ArgumentOutOfRangeException">The mixture has no component with this index.</exception>
    /// <exception cref="PropertyNotAvailableException">
    /// The state has two phases with different values. Ask <see cref="Liquid"/> or <see cref="Vapour"/> instead.
    /// </exception>
    public abstract double FugacityCoefficientOf(int component);

    /// <summary>
    /// Chemical potential of a component in J/mol. The sum over all components, weighted with their mole fractions, is the
    /// molar Gibbs energy.
    /// </summary>
    /// <param name="component">Index of the component.</param>
    /// <exception cref="ArgumentOutOfRangeException">The mixture has no component with this index.</exception>
    /// <exception cref="PropertyNotAvailableException">The model does not provide it.</exception>
    public abstract double ChemicalPotentialOf(int component);

    /// <summary>
    /// K value of a component: its mole fraction in the vapour divided by that in the liquid. It is above 1 for a component that
    /// collects in the vapour.
    /// </summary>
    /// <param name="component">Index of the component.</param>
    /// <exception cref="ArgumentOutOfRangeException">The mixture has no component with this index.</exception>
    /// <exception cref="PropertyNotAvailableException">
    /// The state has no <see cref="Liquid"/> and <see cref="Vapour"/>, or the mixture does not contain any of the component.
    /// </exception>
    public double KValueOf(int component)
    {
        Model.ThrowIfNotComponent(component);
        if (Liquid is not { } liquid || Vapour is not { } vapour)
        {
            throw new PropertyNotAvailableException(
                $"A K value compares liquid and vapour, but the mixture is {Phase}. Create the state with a vapour quality as input.");
        }

        double inLiquid = liquid.Model.Composition[component];
        return inLiquid > 0
            ? vapour.Model.Composition[component] / inLiquid
            : throw new PropertyNotAvailableException(
                $"{Model.Components[component]} has no K value, because the liquid does not contain any.");
    }

    /// <summary>
    /// Relative volatility of a component: its K value divided by that of another component. A distillation separates the two easily if
    /// it is far from 1.
    /// </summary>
    /// <param name="component">Index of the component.</param>
    /// <param name="other">Index of the component with which it is compared.</param>
    /// <exception cref="ArgumentOutOfRangeException">The mixture has no component with one of the indices.</exception>
    /// <exception cref="PropertyNotAvailableException">
    /// One of the K values does not exist, or the other component does not evaporate at all.
    /// </exception>
    public double RelativeVolatilityOf(int component, int other)
    {
        double ofComponent = KValueOf(component);
        double ofOther = KValueOf(other);
        return ofOther > 0
            ? ofComponent / ofOther
            : throw new PropertyNotAvailableException(
                $"No volatility can be compared with that of {Model.Components[other]}, because the vapour does not contain any.");
    }

    /// <summary>
    /// How much the Gibbs energy rises when a trace of another phase is formed at the same temperature and pressure, divided
    /// by the amount of this phase and by R·T. If it is negative for any composition, the mixture is not stable as it is.
    /// Between the two phases of an equilibrium it is zero.
    /// </summary>
    /// <remarks>
    /// This is sum w_i·(ln f_i(w) - ln f_i), with the fractions w_i and the fugacities f_i(w) of the other phase. Of gas and
    /// liquid, the one with the lower Gibbs energy forms. See M. L. Michelsen, The isothermal flash problem, part I, Fluid
    /// Phase Equilib. 9 (1982) 1.
    /// </remarks>
    /// <param name="other">Composition of the other phase.</param>
    /// <returns>The distance. It is infinite if the other phase contains a component that the mixture does not have.</returns>
    /// <exception cref="PropertyNotAvailableException">The model does not provide it.</exception>
    public virtual double TangentPlaneDistance(Composition other) =>
        throw new PropertyNotAvailableException($"The model of {Model.Name} does not provide a tangent plane distance.");

    /// <summary>
    /// Calculates how much the properties differ from those of an ideal mixture, for example the heat of mixing. This needs
    /// one more state for each component, so keep the result.
    /// </summary>
    /// <exception cref="PropertyNotAvailableException">The model does not provide it.</exception>
    /// <exception cref="OutOfRangeException">
    /// A pure component does not exist at the temperature and pressure of the mixture, for example because it is solid, or the
    /// mixture is a stretched liquid with a negative pressure.
    /// </exception>
    /// <exception cref="SolutionNotFoundException">
    /// A pure component has no single state there, for example because it boils. The components of <see cref="AmmoniaWaterModel"/> and
    /// <see cref="CubicModel"/> are the exception: one that boils exactly at this pressure is taken for liquid or vapour.
    /// </exception>
    public ExcessProperties CalculateExcessProperties() => new(this);
}
