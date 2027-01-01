namespace CoolPropSharp;

/// <summary>
/// A fluid together with the equations that describe it.
/// </summary>
/// <remarks>
/// A model never changes after construction. Create it once, reuse it, and share it freely between threads.
/// </remarks>
public abstract class FluidModel
{
    /// <summary>Name of the fluid or mixture, for example "Water".</summary>
    public abstract string Name { get; }

    /// <summary>Molar mass in kg/mol.</summary>
    public abstract double MolarMass { get; }

    /// <summary>Names and identifiers of the fluid. For a mixture, those of its first component.</summary>
    /// <exception cref="PropertyNotAvailableException">The model has no description of its fluid.</exception>
    public virtual FluidDescription Description =>
        throw new PropertyNotAvailableException($"There is no description of '{Name}' in this model.");

    /// <summary>
    /// Finds the state of the fluid from two known properties, given in any order.
    /// </summary>
    /// <param name="first">The first known property.</param>
    /// <param name="firstValue">Its value in SI units.</param>
    /// <param name="second">The second known property.</param>
    /// <param name="secondValue">Its value in SI units.</param>
    /// <param name="imposedPhase">
    /// Set this only when the phase is known. The phase is then not determined, which makes it possible to
    /// calculate metastable states, but also makes a wrong phase give a wrong result.
    /// </param>
    /// <exception cref="UnsupportedInputException">This model cannot start from these two properties.</exception>
    /// <exception cref="OutOfRangeException">A value lies outside the range of the equations.</exception>
    /// <exception cref="SolutionNotFoundException">No state with these properties could be found.</exception>
    public abstract FluidState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null);

    /// <summary>
    /// Returns a value that belongs to the fluid itself and not to a state, such as the critical temperature.
    /// </summary>
    /// <exception cref="PropertyNotAvailableException">The value is not known for this fluid.</exception>
    public abstract double Constant(Property property);

    /// <summary>
    /// Calculates a curve on which the fluid behaves like an ideal gas in one respect, for example the inversion curve of the
    /// Joule-Thomson effect. The curve leaves the range of the equation of state, whatever the settings are.
    /// </summary>
    /// <param name="curve">Which curve.</param>
    /// <returns>
    /// The points in the order of the curve, beginning in the gas at about 1 bar. It ends where the fluid would boil or
    /// separate, at the triple point, or at 1000 times the critical pressure. For mixtures and cubic equations, the lowest
    /// temperature of the model takes the place of the triple point. A curve also ends where the equation loses its meaning,
    /// but of all pure fluids this is only so for the Joule inversion of R123. Among mixtures, the Joule inversion of ammonia with
    /// water ends so, at an impossible temperature. Whether the fluid would freeze is not considered.
    /// </returns>
    /// <exception cref="PropertyNotAvailableException">The model does not provide it.</exception>
    /// <exception cref="SolutionNotFoundException">
    /// The equation of state has no such curve, or the fluid is not a stable gas where the curve would begin.
    /// </exception>
    public virtual IReadOnlyList<IdealCurvePoint> CalculateIdealCurve(IdealCurve curve) =>
        throw new PropertyNotAvailableException($"The model of '{Name}' does not provide ideal curves.");

    /// <summary>The name of the fluid.</summary>
    public override string ToString() => Name;
}
