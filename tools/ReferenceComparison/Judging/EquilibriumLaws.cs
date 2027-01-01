using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Tests a state of a mixture against the laws of equilibrium: equal fugacities and pressures, closed material balance, and
/// no other phase with a lower Gibbs energy. The numbers come from the equation of state of the original.
/// </summary>
internal static class EquilibriumLaws
{
    public static readonly KnownDefect Names = new(
        "M6", "The phase with the lower density in kg/m3 is called the liquid");

    public static readonly KnownDefect NoEquilibrium = new(
        "M7", "The phases have different fugacities, or they do not add up to the mixture");

    private static readonly KnownDefect s_unstable = new(
        "M1", "The mixture has a lower Gibbs energy with another phase, which the original does not find");

    public static readonly KnownDefect ImpossibleDensity = new(
        "M2", "A phase has a density between gas and liquid, where the equation has no meaning");

    private static readonly KnownDefect s_samePhases = new(
        "M9", "Both phases are the same one, so that nothing boils");

    /// <summary>Returns the first law that a state violates, or null if it passes all tests.</summary>
    /// <param name="state">The state.</param>
    /// <param name="mixture">Evaluates the equation of state.</param>
    /// <param name="rivals">Phases that may be more stable, provided that they belong to the same condition.</param>
    /// <param name="isThorough">Whether to look for more liquids, which takes several times as long.</param>
    public static KnownDefect? FindError(
        StateOfMixture state, OriginalMixture mixture, PhaseOfMixture[] rivals, bool isThorough = false)
    {
        const double AccuracyOfPressure = 1e-6;
        var phases = state.Phases
            .Select(phase => (Phase: phase, Values: mixture.Evaluate(phase, state.Temperature))).ToArray();
        if (state.Phases.Any(phase => !mixture.IsGasOrLiquid(phase, state.Temperature)))
        {
            return ImpossibleDensity;
        }

        if (phases.Length == 2 && AreTheSame(phases[0].Phase, phases[1].Phase))
        {
            return s_samePhases;
        }

        // A cold liquid has almost no pressure, and rounding errors of its large parts remain.
        double Rounding(PhaseOfMixture phase) => 1e-10 * phase.Density * 8.314 * state.Temperature;
        bool hasPressure = phases.All(phase => Math.Abs(phase.Values.Pressure - state.Pressure)
            <= AccuracyOfPressure * state.Pressure + Rounding(phase.Phase));
        if (!hasPressure || !IsBalanced(state, mixture.Whole)
            || !HaveEqualFugacities(phases[0].Phase, phases[0].Values.LogFugacities, phases[^1].Values.LogFugacities))
        {
            return NoEquilibrium;
        }

        // Both are equal, except for components of which one phase contains nothing.
        double[] logFugacities = [.. Enumerable.Range(0, mixture.Whole.Length)
            .Select(i => phases.MaxBy(phase => phase.Phase.Fractions[i]).Values.LogFugacities[i])];
        PhaseOfMixture[] liquids = [.. rivals, .. LiquidsOfComponents(state, logFugacities, mixture, isThorough)];
        if (HasBetterPhase(state, logFugacities, mixture, liquids))
        {
            return s_unstable;
        }

        return phases.Length == 2 && MassDensityOf(state.Phases[0], mixture) < MassDensityOf(state.Phases[1], mixture)
            ? Names
            : null;
    }

    /// <summary>
    /// Every uniform phase is in equilibrium with itself, at any temperature and pressure. If two phases differ by d, their
    /// fugacities differ by about d^3 only, which is no longer visible for such a small d. Real phases are so similar only
    /// within about d^2 = 1e-6 of the critical temperature.
    /// </summary>
    private static bool AreTheSame(PhaseOfMixture one, PhaseOfMixture other)
    {
        const double Difference = 1e-3;
        return Math.Abs(one.Density / other.Density - 1) < Difference
            && one.Fractions.Zip(other.Fractions, (x, y) => Math.Abs(x - y)).Max() < Difference;
    }

    private static bool IsBalanced(StateOfMixture state, double[] whole)
    {
        const double AccuracyOfFractions = 1e-6;
        return whole.Select((fraction, i) => state.Phases.Sum(phase => phase.Amount * phase.Fractions[i]) - fraction)
            .All(difference => Math.Abs(difference) < AccuracyOfFractions);
    }

    private static bool HaveEqualFugacities(PhaseOfMixture phase, double[] first, double[] second)
    {
        const double AccuracyOfLogFugacity = 2e-6;
        const double Trace = 1e-30; // A phase with less of a component has no exact fugacity in the original.
        return first.Zip(second, (one, other) => Math.Abs(one - other))
            .Where((_, i) => phase.Fractions[i] > Trace)
            .All(difference => difference < AccuracyOfLogFugacity);
    }

    /// <summary>
    /// Whether another phase lies below the tangent plane of the Gibbs energy at this one. The candidates are the phases of
    /// both libraries, the liquid that each component would form, and those into which our library would split each phase of
    /// the state. It does not matter where a candidate comes from: the distance is calculated with the original.
    /// </summary>
    private static bool HasBetterPhase(
        StateOfMixture state, double[] logFugacities, OriginalMixture mixture, PhaseOfMixture[] rivals)
    {
        const double SmallestDistance = -1e-8;
        const double AccuracyOfPressure = 1e-6;
        return rivals
            .Concat(state.Phases.SelectMany(phase => SharpMixture.SplitPhase(phase, state, mixture)))
            .Any(rival =>
            {
                (double[] other, double pressure) = mixture.Evaluate(rival, state.Temperature);
                double distance = rival.Fractions
                    .Select((fraction, i) => fraction > 0 ? fraction * (other[i] - logFugacities[i]) : 0).Sum();
                return distance < SmallestDistance
                    && Math.Abs(pressure / state.Pressure - 1) < AccuracyOfPressure
                    && mixture.IsGasOrLiquid(rival, state.Temperature);
            });
    }

    /// <summary>
    /// The liquids of each component with traces of the others. If the equation has no such liquid, there can still be one of
    /// the component with a part of the mixture.
    /// </summary>
    private static IEnumerable<PhaseOfMixture> LiquidsOfComponents(
        StateOfMixture state, double[] logFugacities, OriginalMixture mixture, bool isThorough)
    {
        const int Steps = 8;
        return Enumerable.Range(0, mixture.Whole.Length).SelectMany(component =>
        {
            double[] With(double part) =>
                [.. mixture.Whole.Select((fraction, i) => part * fraction + (i == component ? 1 : 0))];

            double[] parts = isThorough ? [0.1, 0.25, 0.5, 1, 2, 4] : [0.25, 0.5, 1, 2, 4];
            return LiquidsFrom(With(1e-3), Steps, state, logFugacities, mixture)
                .Concat(parts.SelectMany(part =>
                    LiquidsFrom(With(part), isThorough ? Steps : 1, state, logFugacities, mixture)));
        });
    }

    /// <summary>
    /// Starts with a liquid of the given amounts. In some steps, it gets the composition that it would have with the given
    /// fugacities.
    /// </summary>
    private static IEnumerable<PhaseOfMixture> LiquidsFrom(
        double[] amounts, int steps, StateOfMixture state, double[] logFugacities, OriginalMixture mixture)
    {
        for (int step = 0; step < steps && SharpMixture.LiquidOf(amounts, state, mixture) is { } liquid; step++)
        {
            yield return liquid;
            double[] now = mixture.Evaluate(liquid, state.Temperature).LogFugacities;
            double[] logAmounts = [.. liquid.Fractions.Select((x, i) => Math.Log(x) + logFugacities[i] - now[i])];
            double largest = logAmounts.Max();
            amounts = [.. logAmounts.Select(logAmount => Math.Exp(logAmount - largest))];
        }
    }

    private static double MassDensityOf(PhaseOfMixture phase, OriginalMixture mixture) =>
        phase.Density * phase.Fractions.Zip(mixture.MolarMasses, (fraction, mass) => fraction * mass).Sum();
}
