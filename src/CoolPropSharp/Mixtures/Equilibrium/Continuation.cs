namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>Reaches a distant equilibrium in several steps, each of which starts from the last solution.</summary>
internal static class Continuation
{
    /// <summary>
    /// Changes one variable of a known equilibrium. A step that fails is halved, and one that succeeds is doubled.
    /// </summary>
    /// <param name="start">The known equilibrium.</param>
    /// <param name="from">The value of the variable there.</param>
    /// <param name="to">The wanted value.</param>
    /// <param name="smallestStep">The search ends without a result if an even smaller step would be needed.</param>
    /// <param name="solveAt">Solves for a value of the variable that is close to that of a known equilibrium.</param>
    /// <returns>The equilibrium with the wanted value, or null.</returns>
    public static PhasePair? Follow(
        PhasePair start, double from, double to, double smallestStep, Func<PhasePair, double, PhasePair?> solveAt)
    {
        PhasePair now = start;
        double value = from;
        double step = to - from;
        while (value != to)
        {
            double next = Math.Abs(step) >= Math.Abs(to - value) ? to : value + step;
            if (solveAt(now, next) is { } solved)
            {
                (now, value) = (solved, next);
                step *= 2;
                continue;
            }

            step /= 2;
            if (Math.Abs(step) < smallestStep)
            {
                return null;
            }
        }

        return now;
    }
}
