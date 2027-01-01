namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>
/// The states of liquid and vapour that have one quantity in common, for example the vapour quality or the temperature:
/// M. L. Michelsen, Fluid Phase Equilib. 4 (1980) 1.
/// </summary>
/// <remarks>
/// The line is followed in steps. Each state is so close to the last one that it cannot be missed, even where the line
/// turns round. The search therefore never ends at the useless solution in which both phases are the same. The original
/// can; see 10-7.8 in docs/DIFFERENCES.md.
/// </remarks>
/// <param name="equations">The equations that every state satisfies.</param>
/// <param name="known">The quantity that all states have in common.</param>
internal sealed class EquilibriumLine(EquilibriumEquations equations, Specification known)
{
    /// <summary>In Pa. Lines of mixtures that do not mix at any pressure go on for ever.</summary>
    private const double HighestPressure = 1e10;

    /// <summary>
    /// How much more a change of ln T counts than one of ln K_i, ln p or the quality. Everything depends strongly on the
    /// temperature.
    /// </summary>
    private const double WeightOfTemperature = 10;

    /// <summary>The quantity that all states have in common.</summary>
    public Specification Known => known;

    /// <summary>
    /// Follows the line from one state to another. Returns null if the line ends before, for example at the critical
    /// point.
    /// </summary>
    /// <param name="start">A state on the line.</param>
    /// <param name="target">What the wanted state is known by.</param>
    public PhasePair? FindFrom(EquilibriumPoint start, Specification target)
    {
        const int MaximumSteps = 400;
        const double FirstStep = 0.2;
        const double LongestStep = 1;
        const double ShortestStep = 1e-6;
        const double Shortening = 1.0 / 3;
        const double Lengthening = 1.5;

        EquilibriumPoint point = start;
        double sign = Math.Sign(target.Value - ValueAt(start, target));
        double[]? direction = null;
        double size = FirstStep;
        for (int i = 0; i < MaximumSteps && size > ShortestStep; i++)
        {
            if (SolveAt(point, target) is { } direct)
            {
                return direct;
            }

            direction = NextDirection(point, target.Quantity, sign, direction);
            if (direction is null)
            {
                return null;
            }

            EquilibriumPoint? next = SolveBeyond(point, direction, size);
            if (next is not null && IsBetween(point, next, target))
            {
                if (FindBetween(point, next, target) is { } found)
                {
                    return found;
                }

                // The density can change by a factor of thousand between two states. Then it has to be approached slowly.
                next = null;
            }

            if (next is null)
            {
                size *= Shortening;
                continue;
            }

            if (AreSamePhase(next) || next.Phases.Pressure > HighestPressure)
            {
                return null;
            }

            point = next;
            size = Math.Min(LongestStep, Lengthening * size);
        }

        return null;
    }

    /// <summary>
    /// Whether liquid and vapour do not differ, as at the critical point. The same composition alone is not sufficient:
    /// it also occurs in an azeotrope, and almost in water with a trace of salt. States still closer to the critical
    /// point are not calculated, because rounding errors would decide about them.
    /// </summary>
    public bool AreSamePhase(EquilibriumPoint point)
    {
        const double SmallestDifference = 5e-3;
        double excess = point.Phases.Liquid.PackingFraction - point.Phases.Vapour.PackingFraction;
        return excess <= 0
            || (excess < SmallestDifference
                && point.Unknowns.Take(equations.LogTemperature).All(ratio => Math.Abs(ratio) < SmallestDifference));
    }

    /// <summary>Whether a step from one state to another one has led past the wanted state.</summary>
    private bool IsBetween(EquilibriumPoint before, EquilibriumPoint after, Specification target) =>
        (ValueAt(before, target) - target.Value) * (ValueAt(after, target) - target.Value) < 0;

    /// <summary>Goes straight to the wanted state if it is close, and returns null otherwise.</summary>
    private PhasePair? SolveAt(EquilibriumPoint point, Specification target)
    {
        const double Close = 0.05;
        const double LargestChange = 0.5;
        double distance = target.Value - ValueAt(point, target);
        if (distance == 0)
        {
            return point.Phases;
        }

        double weight = target.Quantity == equations.LogTemperature ? WeightOfTemperature : 1;
        if (weight * Math.Abs(distance) > Close)
        {
            return null;
        }

        if (equations.DirectionAt(point, target, known) is not { } rates)
        {
            return null;
        }

        double[] start = [.. point.Unknowns.Zip(rates, (value, rate) => value + rate * distance)];
        bool isGentle = rates.All(rate => Math.Abs(rate * distance) <= LargestChange);
        return isGentle && equations.Solve(start, point.Phases, target, known) is { } found && !AreSamePhase(found)
            ? found.Phases
            : null;
    }

    /// <summary>Finds the wanted state between two neighbouring states.</summary>
    private PhasePair? FindBetween(EquilibriumPoint before, EquilibriumPoint after, Specification target)
    {
        double from = ValueAt(before, target);
        double part = (target.Value - from) / (ValueAt(after, target) - from);
        EquilibriumPoint nearest = part < 0.5 ? before : after;
        double[] start = [.. before.Unknowns.Zip(after.Unknowns, (a, b) => a + part * (b - a))];
        return equations.Solve(start, nearest.Phases, target, known) is { } found && !AreSamePhase(found)
            ? found.Phases
            : null;
    }

    /// <summary>
    /// Returns the direction in which the line goes on, as the changes of all unknowns in a step of size 1. Returns
    /// null if it cannot be found.
    /// </summary>
    /// <param name="point">The last state.</param>
    /// <param name="first">The unknown that changes in the first step.</param>
    /// <param name="sign">The sign of its change.</param>
    /// <param name="last">The last direction, or null in the first step.</param>
    private double[]? NextDirection(EquilibriumPoint point, int first, double sign, double[]? last)
    {
        // The unknown that changed most in the last step is used, because at a turning point others do not change.
        int leading = last is null ? first : MostChanging(last);
        double leadingSign = last is null ? sign : Math.Sign(last[leading]);
        var leader = new Specification(leading, equations.ValueOf(leading, point.Unknowns, point.Phases));
        if (equations.DirectionAt(point, leader, known) is not { } rates)
        {
            return null;
        }

        double largest = Weigh(rates, MostChanging(rates));
        return [.. rates.Select(rate => leadingSign * rate / largest)];
    }

    /// <summary>Returns the next state at a certain distance, or null if none was found.</summary>
    private EquilibriumPoint? SolveBeyond(EquilibriumPoint point, double[] direction, double size)
    {
        int leading = MostChanging(direction);
        double change = size * direction[leading];

        // Close to the critical point the ratios go to 1. A step must not pass it unnoticed.
        if (leading < equations.LogTemperature && change * point.Unknowns[leading] < 0)
        {
            change = Math.Sign(change) * Math.Min(Math.Abs(change), 0.5 * Math.Abs(point.Unknowns[leading]));
        }

        double part = change / direction[leading];
        double[] start = [.. point.Unknowns.Zip(direction, (value, rate) => value + part * rate)];
        return equations.Solve(
            start, point.Phases, new Specification(leading, start[leading]), known);
    }

    private double ValueAt(EquilibriumPoint point, Specification target) =>
        equations.ValueOf(target.Quantity, point.Unknowns, point.Phases);

    private int MostChanging(double[] changes) =>
        Enumerable.Range(0, equations.Count).MaxBy(i => Weigh(changes, i));

    private double Weigh(double[] changes, int unknown) =>
        Math.Abs(changes[unknown]) * (unknown == equations.LogTemperature ? WeightOfTemperature : 1);
}
