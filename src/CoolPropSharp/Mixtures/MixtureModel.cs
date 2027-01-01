using System.Globalization;

namespace CoolPropSharp;

/// <summary>
/// Several fluids mixed in fixed proportions, together with the equations that describe them.
/// </summary>
/// <remarks>
/// Like every model it never changes. Another composition, or another parameter of the equations, gives a new model.
/// </remarks>
public abstract class MixtureModel : FluidModel
{
    /// <summary>The name of each component.</summary>
    public abstract IReadOnlyList<string> Components { get; }

    /// <summary>The mole fraction of each component, in the order of <see cref="Components"/>.</summary>
    public abstract Composition Composition { get; }

    /// <summary>Components with their mole fractions, for example "Methane[0.9]&amp;Ethane[0.1]".</summary>
    public override string Name => string.Join('&', Components.Zip(
        Composition, (name, fraction) => $"{name}[{fraction.ToString(CultureInfo.InvariantCulture)}]"));

    /// <inheritdoc/>
    public abstract override MixtureState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null);

    /// <summary>Returns the same equations with another composition. This model is not changed.</summary>
    /// <param name="composition">One fraction per component, in the order of <see cref="Components"/>.</param>
    /// <exception cref="ArgumentException">The number of fractions is not the number of components.</exception>
    public abstract MixtureModel WithComposition(Composition composition);

    /// <summary>Returns the same mixture with another zero of enthalpy and entropy. This model is not changed.</summary>
    /// <remarks>
    /// <para>
    /// Every component gets the same change per kilogram, so that this mixture has the agreed values at the reference state. In
    /// J/kg, all values therefore grow by the same number: those of the mixture, those of <see cref="MixtureState.Liquid"/> and
    /// <see cref="MixtureState.Vapour"/>, and those of every other composition. A diagram in kJ/kg only moves. In J/mol, the change
    /// is proportional to the molar mass, so it differs between liquid and vapour.
    /// </para>
    /// <para>
    /// <see cref="WithComposition"/> keeps this change. Energy balances between streams of different compositions stay right that
    /// way, but only the composition with which this method was called has the agreed values exactly. Call it again for a new
    /// composition that shall have them too, but do not mix the values of both models in one balance.
    /// </para>
    /// <para>
    /// Mixtures with critical points below 0 °C, such as natural gas, have no boiling liquid at the reference states
    /// <see cref="ReferenceState.Iir"/> and often <see cref="ReferenceState.Ashrae"/>. Use another one there.
    /// </para>
    /// </remarks>
    /// <param name="reference">
    /// The reference state. <see cref="ReferenceState.Default"/> returns to the values of the data files of all components.
    /// </param>
    /// <exception cref="OutOfRangeException">The mixture has no such state.</exception>
    /// <exception cref="PropertyNotAvailableException">The model has no enthalpy or entropy.</exception>
    public virtual MixtureModel WithReferenceState(ReferenceState reference) =>
        throw new PropertyNotAvailableException($"The model of '{Name}' has no enthalpy and entropy that could be changed.");

    /// <summary>
    /// Calculates the border of the region in which the mixture splits into liquid and vapour. This takes many times longer
    /// than one state, so keep the result.
    /// </summary>
    /// <exception cref="PropertyNotAvailableException">The model does not provide it.</exception>
    /// <exception cref="SolutionNotFoundException">The curve could not be followed.</exception>
    public virtual PhaseEnvelope CalculatePhaseEnvelope() =>
        throw new PropertyNotAvailableException($"The model of '{Name}' does not provide a phase envelope.");

    /// <summary>
    /// Calculates the bubble curve and the dew curve over all compositions of a mixture of two components, at one pressure (T-x
    /// diagram) or at one temperature (p-x diagram). The composition of this model has no influence. This takes many times longer than
    /// one state, so keep the result.
    /// </summary>
    /// <param name="property">The property that is the same in the whole diagram: pressure or temperature.</param>
    /// <param name="value">Its value in Pa or K.</param>
    /// <exception cref="ArgumentException">The property is another one.</exception>
    /// <exception cref="PropertyNotAvailableException">
    /// The mixture does not have two components, or the model does not provide a diagram.
    /// </exception>
    /// <exception cref="OutOfRangeException">The value is outside the range of the equations.</exception>
    /// <exception cref="SolutionNotFoundException">No composition with liquid and vapour was found at this condition.</exception>
    public virtual PhaseDiagram CalculatePhaseDiagram(Property property, double value) =>
        throw new PropertyNotAvailableException($"The model of '{Name}' does not provide a phase diagram.");

    /// <summary>
    /// Calculates the curve on which the uniform mixture becomes unstable against small disturbances. Between this curve and
    /// the phase envelope, a mixture can stay uniform for some time although two phases would be more stable. All critical
    /// points lie on the curve.
    /// </summary>
    /// <returns>Points from low to high density. The pressure of a stretched liquid is negative.</returns>
    /// <exception cref="PropertyNotAvailableException">The model does not provide it.</exception>
    public virtual IReadOnlyList<SpinodalPoint> CalculateSpinodal() =>
        throw new PropertyNotAvailableException($"The model of '{Name}' does not provide a spinodal.");

    /// <summary>
    /// Searches all critical points, stable and unstable. A mixture can have one, several or none. This takes many times
    /// longer than one state, so keep the result.
    /// </summary>
    /// <exception cref="PropertyNotAvailableException">The model does not provide them.</exception>
    public virtual IReadOnlyList<CriticalPoint> FindCriticalPoints() =>
        throw new PropertyNotAvailableException($"The model of '{Name}' does not provide critical points.");

    /// <summary>
    /// Returns one of the components as a pure fluid with the same equation as in the mixture. Excess properties are the
    /// differences from it.
    /// </summary>
    /// <param name="component">Index of the component.</param>
    /// <exception cref="PropertyNotAvailableException">The model does not provide it.</exception>
    internal virtual FluidModel PureComponent(int component) =>
        throw new PropertyNotAvailableException($"The model of '{Name}' does not provide excess properties.");

    /// <exception cref="ArgumentOutOfRangeException">There is no component with this index.</exception>
    internal void ThrowIfNotComponent(int component)
    {
        if (component < 0 || component >= Components.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(component),
                component,
                $"There is no such component. The model has {Components.Count}, and the first one has the index 0.");
        }
    }

    /// <exception cref="ArgumentOutOfRangeException">There is no component with one of the indices.</exception>
    /// <exception cref="ArgumentException">Both are the same component.</exception>
    internal void ThrowIfNotPair(int first, int second)
    {
        ThrowIfNotComponent(first);
        ThrowIfNotComponent(second);
        if (first == second)
        {
            throw new ArgumentException($"The component {first} has no interaction with itself. Name two different ones.");
        }
    }
}
