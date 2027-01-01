namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Notices where a search along a line of constant temperature or pressure crosses a condition at which three phases exist.
/// </summary>
/// <remarks>
/// The two stable phases on one side of this condition are not those on the other side, so every property of the mixture jumps.
/// If a property always rises or always falls along the line, a value within the jump belongs to three phases and to nothing else.
/// Without this class, a search for it would close in on the jump until numbers have no more digits. A property that turns back,
/// such as the enthalpy along the pressure, can have the same value elsewhere, and its search needs the points beside the jump.
/// </remarks>
internal sealed class ThreePhaseLine
{
    /// <summary>A part of the temperature or pressure. States that are closer to each other have almost the same phases.</summary>
    private const double Nearby = 1e-7;

    /// <summary>
    /// In mol/mol. Along one pair of phases, the compositions change less than this between two states that are nearby. Even
    /// close to a critical point, they change with a root of the distance only.
    /// </summary>
    private const double DifferentComposition = 0.01;

    /// <summary>
    /// As a part of the density. A gas can have almost the composition of the liquid that takes its place, for example that of
    /// carbon dioxide beside water. Densities that can change fast are those close to a critical point, and there they are similar.
    /// </summary>
    private const double DifferentDensity = 0.1;

    /// <summary>
    /// A part of the jump. A value that is closer to one of its ends may belong to a state with two phases right beside the line.
    /// </summary>
    private const double Margin = 1e-3;

    private Side? _above;
    private Side? _below;
    private double _start = double.NaN;
    private double _end = double.NaN;

    /// <summary>Whether a condition lies within a jump that has been found.</summary>
    public bool Contains(double condition) => condition > _start && condition < _end;

    /// <summary>Takes note of a state that the search has examined.</summary>
    /// <param name="condition">The temperature or pressure of the state, whichever the search varies.</param>
    /// <param name="state">The stable state.</param>
    /// <param name="difference">Its property minus the wanted value.</param>
    public void Examine(double condition, StableState state, double difference)
    {
        var side = new Side(condition, state, Math.Abs(difference));
        if (difference > 0)
        {
            _above = side;
        }
        else
        {
            _below = side;
        }

        if (_above is { } above && _below is { } below
            && Math.Abs(above.Condition - below.Condition) < Nearby * condition
            && Math.Min(above.Distance, below.Distance) > Margin * (above.Distance + below.Distance)
            && HaveDifferentPhases(above.State, below.State))
        {
            _start = Math.Min(above.Condition, below.Condition);
            _end = Math.Max(above.Condition, below.Condition);
        }
    }

    /// <summary>
    /// Whether one phase has been replaced by another. Two liquids that only change places, because now the other one is denser,
    /// are still the same.
    /// </summary>
    private static bool HaveDifferentPhases(StableState first, StableState second) =>
        first.Pair is { } a && second.Pair is { } b
        && (Differ(a.Liquid, b.Liquid) || Differ(a.Vapour, b.Vapour))
        && (Differ(a.Liquid, b.Vapour) || Differ(a.Vapour, b.Liquid));

    private static bool Differ(UniformPhase first, UniformPhase second) =>
        first.Composition.Zip(second.Composition, (one, other) => Math.Abs(one - other)).Max() > DifferentComposition
        || Math.Abs(first.Density / second.Density - 1) > DifferentDensity;

    /// <summary>The last state on one side of the wanted value.</summary>
    /// <param name="Condition">Its temperature or pressure.</param>
    /// <param name="State">The state.</param>
    /// <param name="Distance">How far its property is from the wanted value.</param>
    private readonly record struct Side(double Condition, StableState State, double Distance);
}
