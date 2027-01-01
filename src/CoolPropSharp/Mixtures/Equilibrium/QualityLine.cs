using System.Collections.Immutable;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// All states in which a mixture has the same vapour quality, from low temperatures to the critical point. For a quality of 0
/// this is the bubble line, and for 1 the dew line.
/// </summary>
/// <remarks>
/// Every point is an exact equilibrium. The next one is guessed from the last two, and solved with one variable held constant:
/// always the one that changes fastest. So the line can be followed where temperature or pressure turn back. At the critical
/// point both phases are equal, and there the line ends. Whether a third phase would be more stable is not tested.
/// </remarks>
internal sealed class QualityLine
{
    private readonly EquilibriumSolver _solver;
    private readonly KnownProperty _quality;
    private readonly ConditionRange _range;
    private readonly ImmutableArray<PhasePair> _points;

    /// <param name="solver">Solves the equations of equilibrium for the mixture.</param>
    /// <param name="start">A state with about the wanted quality.</param>
    /// <param name="quality">The molar or the mass quality.</param>
    /// <param name="range">Where the line is followed.</param>
    public QualityLine(EquilibriumSolver solver, PhasePair start, KnownProperty quality, ConditionRange range)
    {
        const double SmallChange = 0.01; // of ln T
        _solver = solver;
        _quality = quality;
        _range = range;
        _points = SolveAt(start, VariablesOf(start), solver.LogTemperature) is { } exact
            ? [.. Follow(exact, -SmallChange).Reverse(), exact, .. Follow(exact, SmallChange)]
            : [];
    }

    /// <summary>The number of points that were calculated in advance.</summary>
    public int Count => _points.Length;

    /// <summary>Returns a state of the line.</summary>
    /// <param name="position">
    /// From 0 to <see cref="Count"/> - 1. A whole number is one of the points, and the numbers between are states between them.
    /// </param>
    /// <returns>The state, or null if it cannot be calculated, which happens close to the critical point only.</returns>
    public PhasePair? StateAt(double position)
    {
        int index = Math.Min((int)position, Count - 1);
        double share = position - index;
        if (share == 0)
        {
            return _points[index];
        }

        (PhasePair first, PhasePair second) = (_points[index], _points[index + 1]);
        double[] change = Difference(first, second);
        (PhasePair closest, PhasePair other) = share < 0.5 ? (first, second) : (second, first);
        double[] guess = Move(first, change, share);
        int varied = FastestOf(change);
        return SolveAt(closest, guess, varied) ?? SolveAt(other, guess, varied);
    }

    /// <summary>Follows the line in one direction as long as possible.</summary>
    /// <param name="start">The first point, which is not returned again.</param>
    /// <param name="firstChange">The change of ln T to the next point.</param>
    private IEnumerable<PhasePair> Follow(PhasePair start, double firstChange)
    {
        const double Growth = 1.5;
        const int MostPoints = 500; // Usually, there are less than 100.
        double[] direction = new double[_solver.LogPressure + 1];
        direction[_solver.LogTemperature] = Math.Sign(firstChange);
        PhasePair now = start;
        double size = Math.Abs(firstChange) / LongestStepOf(_solver.LogTemperature);
        for (int i = 0; i < MostPoints && _range.Contains(now); i++)
        {
            if (StepFrom(now, direction, size) is not { } next)
            {
                yield break;
            }

            direction = Difference(now, next);
            size = Math.Min(1, Growth * LengthOf(direction));
            now = next;
            yield return now;
        }
    }

    /// <summary>Goes one step. If it fails, a shorter one is tried.</summary>
    /// <param name="now">The last point.</param>
    /// <param name="direction">The direction of the line, in any unit.</param>
    /// <param name="size">The size of the step in relation to the longest one.</param>
    private PhasePair? StepFrom(PhasePair now, double[] direction, double size)
    {
        const double SmallestSize = 1e-6;
        int varied = FastestOf(direction);
        for (; size > SmallestSize; size /= 2)
        {
            double[] guess = Move(now, direction, size / LengthOf(direction));
            if (SolveAt(now, guess, varied) is { } next && !next.IsExchanged(now) && IsNextOnLine(now, next, direction))
            {
                return next;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether a step was short enough and did not lead back. Close to the critical point, the densities change faster than
    /// everything else. A step across it exchanges the densities, so their ratio is compared with its sign.
    /// </summary>
    private bool IsNextOnLine(PhasePair now, PhasePair next, double[] direction)
    {
        const double LongestStep = 1.5;
        const double LongestStepOfLogDensityRatio = 0.4;
        const double FastestApproach = 3; // Both phases become equal with a vertical tangent, which a straight line does not foresee.
        double[] step = Difference(now, next);
        double progress = step.Select((part, i) => part * direction[i] / (LongestStepOf(i) * LongestStepOf(i))).Sum();
        double before = Math.Abs(LogDensityRatioOf(now));
        double after = Math.Abs(LogDensityRatioOf(next));
        return progress > 0
            && LengthOf(step) < LongestStep
            && Math.Abs(LogDensityRatioOf(next) - LogDensityRatioOf(now)) < LongestStepOfLogDensityRatio
            && after > before / FastestApproach
            && (!IsNearCriticalPoint(now) || after < before);
    }

    /// <summary>
    /// Whether both phases are so similar that rounding errors could turn the line back. From here on, they must become more
    /// similar with every step.
    /// </summary>
    private static bool IsNearCriticalPoint(PhasePair pair)
    {
        const double SmallDifference = 0.03;
        return Math.Abs(LogDensityRatioOf(pair)) < SmallDifference
            && pair.LogRatios.All(logRatio => Math.Abs(logRatio) < SmallDifference);
    }

    private static double LogDensityRatioOf(PhasePair pair) => Math.Log(pair.Liquid.Density / pair.Vapour.Density);

    /// <summary>Solves the equations for the wanted quality.</summary>
    /// <param name="near">Two phases close to the wanted ones.</param>
    /// <param name="variables">ln K_i, ln T and ln p.</param>
    /// <param name="varied">The number of the variable that keeps its value.</param>
    private PhasePair? SolveAt(PhasePair near, double[] variables, int varied) =>
        _quality.Property == Property.MolarQuality
            ? SolveForMolarQuality(_quality.Value, near, variables, varied)
            : SolveForMassQuality(_quality.Value, near, variables, varied);

    private PhasePair? SolveForMolarQuality(double quality, PhasePair near, double[] variables, int varied)
    {
        (double temperature, double pressure) =
            (Math.Exp(variables[_solver.LogTemperature]), Math.Exp(variables[_solver.LogPressure]));
        double[] logRatios = variables[.._solver.LogTemperature];
        return _solver.MoveTo(near, temperature, pressure, quality, logRatios) is { } moved
            ? _solver.Solve(moved, varied, _solver.Quality)
            : null;
    }

    /// <summary>
    /// The molar quality that belongs to a mass quality depends on the compositions of the phases, so it is corrected until both
    /// agree. If the molar masses of the phases differ much, taking over the corrected value again and again converges slowly or
    /// not at all. So the secant method finds the molar quality that needs no correction.
    /// </summary>
    private PhasePair? SolveForMassQuality(double massQuality, PhasePair near, double[] variables, int varied)
    {
        const double Accuracy = 1e-13; // A few hundred rounding errors of a number near 1.
        const int MostCorrections = 30;
        PhasePair now = near;
        double quality = near.MolarQualityFor(massQuality);
        (double low, double high) = (0, 1);
        (double Quality, double Correction)? last = null;
        for (int i = 0; i < MostCorrections; i++)
        {
            if (SolveForMolarQuality(quality, now, variables, varied) is not { } found)
            {
                if (last is null)
                {
                    return null;
                }

                // There is no state with this quality. Go half of the way back.
                quality = (quality + last.Value.Quality) / 2;
                continue;
            }

            if (Math.Abs(found.MassQuality - massQuality) < Accuracy)
            {
                return found;
            }

            // A straight line through the last two corrections shows where the correction vanishes.
            double correction = found.MolarQualityFor(massQuality) - quality;
            double next = last is { } before
                ? quality - correction / ((correction - before.Correction) / (quality - before.Quality))
                : quality + correction;

            // The mass quality rises with the molar one, so one side is excluded. A step to that side goes to the middle instead.
            (low, high) = correction > 0 ? (quality, high) : (low, quality);
            last = (quality, correction);
            quality = next > low && next < high ? next : (low + high) / 2;
            (now, variables) = (found, VariablesOf(found));
        }

        return null;
    }

    // ---- The variables, in the order in which the solver counts them: ln K_i, ln T, ln p. ----

    private static double[] VariablesOf(PhasePair pair) =>
        [.. pair.LogRatios, Math.Log(pair.Temperature), Math.Log(pair.Pressure)];

    private static double[] Difference(PhasePair from, PhasePair to) =>
        [.. VariablesOf(to).Zip(VariablesOf(from), (after, before) => after - before)];

    private static double[] Move(PhasePair from, double[] direction, double length) =>
        [.. VariablesOf(from).Zip(direction, (variable, part) => variable + length * part)];

    private double LengthOf(double[] step) => step.Select((part, i) => Math.Abs(part) / LongestStepOf(i)).Max();

    private int FastestOf(double[] step) =>
        Enumerable.Range(0, step.Length).MaxBy(i => Math.Abs(step[i]) / LongestStepOf(i));

    /// <summary>The longest step for which a straight line is still a good guess.</summary>
    private double LongestStepOf(int variable)
    {
        const double OfTemperature = 0.03;
        const double OfOthers = 0.4;
        return variable == _solver.LogTemperature ? OfTemperature : OfOthers;
    }
}

/// <summary>The temperatures and pressures between which states are searched.</summary>
/// <param name="LowestTemperature">In K.</param>
/// <param name="LowestPressure">In Pa.</param>
/// <param name="HighestPressure">In Pa.</param>
internal readonly record struct ConditionRange(double LowestTemperature, double LowestPressure, double HighestPressure)
{
    public bool Contains(PhasePair pair) =>
        pair.Temperature >= LowestTemperature && pair.Pressure >= LowestPressure && pair.Pressure <= HighestPressure;
}
