using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Follows the states at which a mixture is in equilibrium with the first trace of a second phase: the dew line, and behind
/// the critical point the bubble line.
/// </summary>
/// <remarks>
/// <para>
/// The idea is that of M. L. Michelsen, Calculation of phase envelopes and critical points for multicomponent mixtures, Fluid
/// Phase Equilib. 4 (1980) 1. Every point is an exact solution. The next one is guessed with the tangent of the line, and
/// solved with one variable held constant: always the one that changes fastest. So there is always one solution nearby, also
/// where temperature or pressure turn back.
/// </para>
/// <para>
/// Here the densities are variables instead of the pressure. Close to a critical point of the mixture or of its main
/// component, only the densities still change noticeably. At the critical point itself both phases are equal, and the
/// equations have no unique solution. But the ln K_i and the logarithm of the ratio of the densities pass through zero there
/// while everything else stays smooth, so a step can simply lead to the other side.
/// </para>
/// </remarks>
internal sealed class SaturationLine
{
    private readonly IMixtureEquation _equation;
    private readonly IMixtureAtComposition _mixture;
    private readonly int _count;

    /// <param name="equation">The equation of the components.</param>
    /// <param name="mixture">The equation for the composition of the mixture.</param>
    public SaturationLine(IMixtureEquation equation, IMixtureAtComposition mixture)
    {
        _equation = equation;
        _mixture = mixture;
        _count = mixture.Composition.Count;
    }

    /// <summary>The number of ln T.</summary>
    public int LogTemperature => _count + 1;

    /// <summary>The number of ln(rho_new / rho), the logarithm of the ratio of both densities.</summary>
    private int LogDensityRatio => _count;

    /// <summary>The number of ln rho, the density of the phase with the composition of the mixture.</summary>
    private int LogDensity => _count + 2;

    /// <summary>Turns a dew point from another solver into a point of the line.</summary>
    /// <returns>The point, or null if it does not satisfy the equations.</returns>
    public SaturationPoint? StartFrom(PhasePair dewPoint)
    {
        double[] variables =
        [
            .. dewPoint.LogRatios.Select(logRatio => -logRatio),
            Math.Log(dewPoint.Liquid.Density / dewPoint.Vapour.Density),
            Math.Log(dewPoint.Temperature),
            Math.Log(dewPoint.Vapour.Density),
        ];
        return Solve(variables, LogDensity);
    }

    /// <summary>The points of the line in the direction of rising density, beginning with the start.</summary>
    /// <returns>Points that end where the line cannot be followed any further.</returns>
    public IEnumerable<SaturationPoint> Follow(SaturationPoint start)
    {
        const double FirstStep = 0.2;
        const double Growth = 1.5;
        SaturationPoint now = start;
        yield return now;

        int varied = LogDensity;
        double[] direction = Tangent(now, varied);
        double size = FirstStep;
        while (true)
        {
            varied = BestToVary(now, direction);
            if (StepFrom(now, direction, varied, size) is not { } step)
            {
                yield break;
            }

            size = Math.Min(1, Growth * step.Size);
            double change = step.Next.Variables[varied] - now.Variables[varied];
            now = step.Next;
            yield return now;

            // The tangent is calculated for a rising variable. The line may go on in the opposite direction.
            direction = [.. Tangent(now, varied).Select(part => part * Math.Sign(change))];
        }
    }

    /// <summary>Finds a point between two neighbours that satisfies a condition.</summary>
    /// <param name="first">A point.</param>
    /// <param name="second">The next one.</param>
    /// <param name="condition">
    /// A function of the point and of the tangent there. It is zero at the wanted point.
    /// </param>
    /// <returns>The point, or null if there is none.</returns>
    public SaturationPoint? FindBetween(
        SaturationPoint first, SaturationPoint second, Func<SaturationPoint, double[], double> condition)
    {
        const double Precision = 1e-11;
        double[] change = Difference(first, second);
        int varied = BestToVary(first, change);
        double from = first.Variables[varied];
        double Evaluate(SaturationPoint point) => condition(point, Tangent(point, varied));

        RootResult root = BracketedRoot.Brent(
            value => PointAt(value) is { } point ? Evaluate(point) : double.NaN,
            new CurvePoint(from, Evaluate(first)),
            new CurvePoint(second.Variables[varied], Evaluate(second)),
            Precision);
        return root.Found ? PointAt(root.Root) : null;

        SaturationPoint? PointAt(double value)
        {
            double share = (value - from) / change[varied];
            return share is 0 ? first
                : share is 1 ? second
                : Solve(Move(first, change, share), varied) ?? FollowTangent(first, value) ?? FollowTangent(second, value);
        }

        SaturationPoint? FollowTangent(SaturationPoint start, double value) =>
            Solve(Move(start, Tangent(start, varied), value - start.Variables[varied]), varied);
    }

    /// <summary>The change of ln p that belongs to a change of the variables.</summary>
    public double ChangeOfLogPressure(SaturationPoint point, double[] change) =>
        (point.Mixture.PressurePerTemperature * point.Temperature * change[LogTemperature]
            + point.Mixture.PressurePerDensity * point.Mixture.Density * change[LogDensity]) / point.Pressure;

    /// <summary>
    /// Adds points close to a critical point if a step has led over one. The line is curved most there, and often temperature
    /// or pressure have their maximum.
    /// </summary>
    /// <param name="before">The last point on one side.</param>
    /// <param name="after">The first point on the other side.</param>
    /// <returns>The points in the order of the line, or nothing if there is no critical point between the two.</returns>
    public IEnumerable<SaturationPoint> PointsNearCriticalPoint(SaturationPoint before, SaturationPoint after)
    {
        bool isBetween = before.Variables[LogDensityRatio] * after.Variables[LogDensityRatio] < 0
            && IsNearCriticalPoint(before);
        return isBetween ? Approach(before).Concat(Approach(after).Reverse()) : [];
    }

    /// <summary>
    /// Points at which the difference between both phases is smaller and smaller.
    /// </summary>
    private IEnumerable<SaturationPoint> Approach(SaturationPoint start)
    {
        const double Closest = 0.003; // Closer to the critical point, rounding errors become noticeable.
        const double Share = 0.4;
        SaturationPoint now = start;
        while (Math.Abs(now.Variables[LogDensityRatio]) > Closest)
        {
            double change = -(1 - Share) * now.Variables[LogDensityRatio];
            double[] tangent = Tangent(now, LogDensityRatio);
            if (Solve(Move(now, tangent, change), LogDensityRatio) is not { } next)
            {
                yield break;
            }

            now = next;
            yield return now;
        }
    }

    /// <summary>
    /// The variable that changes most, in the units of the longest steps. Close to a critical point, it must be one that tells
    /// both phases apart. Otherwise the solver would find two equal phases.
    /// </summary>
    private int BestToVary(SaturationPoint point, double[] step) =>
        Enumerable.Range(0, IsNearCriticalPoint(point) ? _count + 1 : _count + 3)
            .MaxBy(i => Math.Abs(step[i]) / LongestStepOf(i));

    /// <summary>Whether both phases differ so little that a few steps lead to equal ones.</summary>
    private bool IsNearCriticalPoint(SaturationPoint point)
    {
        const int Steps = 3;
        return Enumerable.Range(0, _count + 1).All(i => Math.Abs(point.Variables[i]) < Steps * LongestStepOf(i));
    }

    /// <summary>Goes one step. If it fails, a shorter one is tried.</summary>
    /// <param name="now">The last point.</param>
    /// <param name="direction">The direction of the line, in any unit.</param>
    /// <param name="varied">The number of the variable that gets a fixed value at the new point.</param>
    /// <param name="size">The size of the step in relation to the longest one.</param>
    private (SaturationPoint Next, double Size)? StepFrom(
        SaturationPoint now, double[] direction, int varied, double size)
    {
        const double SmallestSize = 1e-3;
        const double LargestDeviation = 0.5;
        const double LargestChangeOfLogPressure = 1.5; // More means that the search ended at a meaningless density.
        for (; size > SmallestSize; size /= 2)
        {
            double change = ChangeOf(now, varied, size * LongestStepOf(varied) * Math.Sign(direction[varied]));
            double[] guess = Move(now, direction, change / direction[varied]);
            if (Solve(guess, varied) is { } next)
            {
                double[] deviation = [.. next.Variables.Zip(guess, (found, guessed) => found - guessed)];
                if (LengthOf(deviation) < LargestDeviation * LengthOf(Difference(now, next))
                    && Math.Abs(Math.Log(next.Pressure / now.Pressure)) < LargestChangeOfLogPressure)
                {
                    return (next, size);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The change of the varied variable. No point may lie so close to the critical point that both phases are almost equal.
    /// A step that would end there goes on to the other side.
    /// </summary>
    private double ChangeOf(SaturationPoint now, int varied, double wanted)
    {
        const double SmallestDifference = 0.03;
        if (varied > LogDensityRatio)
        {
            return wanted;
        }

        double difference = now.Variables[varied];
        double closest = Math.Min(SmallestDifference, Math.Abs(difference));
        bool isTooClose = Math.Abs(difference + wanted) < closest && difference * wanted < 0;
        return isTooClose ? Math.Sign(wanted) * closest - difference : wanted;
    }

    /// <summary>Newton's method for all variables but one.</summary>
    private SaturationPoint? Solve(double[] guess, int known)
    {
        const double Tolerance = 1e-9;
        const double NoFurtherProgress = 0.5;
        const double Perfect = 1e-13;
        const double LongestStep = 5; // in the units of the longest steps along the line
        const int MaximumSteps = 15;
        var now = new SaturationPoint(_equation, _mixture, guess);
        double errorBefore = double.PositiveInfinity;
        for (int i = 0; i < MaximumSteps; i++)
        {
            (double[] errors, double[,] slopes) = Linearise(now);
            double error = errors.Max(Math.Abs);
            if (error <= Perfect || (error <= Tolerance && error > NoFurtherProgress * errorBefore))
            {
                return IsTrivial(now) ? null : now;
            }

            double[]? step = double.IsFinite(error) ? SolveFor(slopes, errors, known) : null;
            if (step is null || !(LengthOf(step) < LongestStep))
            {
                return null;
            }

            now = new SaturationPoint(_equation, _mixture, Move(now, step, -1));
            errorBefore = error;
        }

        return null;
    }

    /// <summary>The derivative of all variables with respect to one of them along the line.</summary>
    private double[] Tangent(SaturationPoint point, int varied)
    {
        (_, double[,] slopes) = Linearise(point);
        double[] column = [.. Enumerable.Range(0, _count + 2).Select(row => -slopes[row, varied])];
        double[] tangent = SolveFor(slopes, column, varied) ?? throw new SolutionNotFoundException(
            "The curve of the boiling points could not be followed, because its direction is not defined at one point.");
        tangent[varied] = 1;
        return tangent;
    }

    /// <summary>
    /// Returns the errors of the N + 2 equations, and their derivatives with respect to all N + 3 variables: every component
    /// has the same fugacity in both phases, both have the same pressure, and the new fractions add up to 1.
    /// </summary>
    private (double[] Errors, double[,] Slopes) Linearise(SaturationPoint point)
    {
        (PartialProperties mixture, PartialProperties other) = (point.Mixture, point.NewPhase);
        double[,] perAmount = other.LogFugacityPerAmount();
        double sum = point.Amounts.Sum();
        (int equalPressure, int sumOfFractions) = (_count, _count + 1);

        // A difference of the pressure is expressed as the change of density that would remove it.
        double stiffness = Math.Max(Stiffness(mixture), Stiffness(other));
        var errors = new double[_count + 2];
        var slopes = new double[_count + 2, _count + 3];
        errors[equalPressure] = (mixture.Pressure - other.Pressure) / stiffness;
        errors[sumOfFractions] = sum - 1;
        slopes[equalPressure, LogTemperature] = point.Temperature
            * (mixture.PressurePerTemperature - other.PressurePerTemperature) / stiffness;
        slopes[equalPressure, LogDensityRatio] = -other.Density * other.PressurePerDensity / stiffness;
        slopes[equalPressure, LogDensity] =
            (mixture.Density * mixture.PressurePerDensity - other.Density * other.PressurePerDensity) / stiffness;
        for (int i = 0; i < _count; i++)
        {
            double perDensity = other.Density * other.LogFugacityPerDensity(i);
            errors[i] = mixture.LogFugacity(i) - other.LogFugacity(i);
            slopes[i, LogTemperature] = point.Temperature
                * (mixture.LogFugacityPerTemperature(i) - other.LogFugacityPerTemperature(i));
            slopes[i, LogDensityRatio] = -perDensity;
            slopes[i, LogDensity] = mixture.Density * mixture.LogFugacityPerDensity(i) - perDensity;
            for (int j = 0; j < _count; j++)
            {
                // More of a component at constant volume also raises the density. Here the density is constant.
                slopes[i, j] = -(perAmount[i, j] - perDensity) * point.Amounts[j] / sum;
            }

            slopes[equalPressure, i] = -(other.PressurePerAmount(i) - other.Density * other.PressurePerDensity)
                * point.Amounts[i] / (sum * stiffness);
            slopes[sumOfFractions, i] = point.Amounts[i];
        }

        return (errors, slopes);

        static double Stiffness(PartialProperties phase) =>
            Math.Max(Math.Abs(phase.Pressure), Math.Abs(phase.Density * phase.PressurePerDensity));
    }

    /// <summary>
    /// Solves the linear equations for all variables but one, whose change is zero. Returns null if they are singular.
    /// </summary>
    private double[]? SolveFor(double[,] slopes, double[] rightSide, int known)
    {
        int size = _count + 2;
        var matrix = new double[size, size];
        for (int row = 0; row < size; row++)
        {
            for (int column = 0; column < size; column++)
            {
                matrix[row, column] = slopes[row, column < known ? column : column + 1];
            }
        }

        return LinearSystem.TrySolve(matrix, rightSide) is { } solution
            ? [.. solution[..known], 0, .. solution[known..]]
            : null;
    }

    /// <summary>Whether both phases are the same, which satisfies all equations.</summary>
    private bool IsTrivial(SaturationPoint point)
    {
        const double SameDensity = 1e-5;
        const double SameComposition = 1e-6;
        return Math.Abs(point.Variables[LogDensityRatio]) < SameDensity
            && point.Variables.Take(_count).All(logRatio => Math.Abs(logRatio) < SameComposition);
    }

    private static double[] Move(SaturationPoint from, double[] direction, double length) =>
        [.. from.Variables.Zip(direction, (variable, part) => variable + length * part)];

    private static double[] Difference(SaturationPoint from, SaturationPoint to) =>
        [.. to.Variables.Zip(from.Variables, (after, before) => after - before)];

    private double LengthOf(double[] step) => step.Select((part, i) => Math.Abs(part) / LongestStepOf(i)).Max();

    /// <summary>The longest step for which the tangent is still a good guess.</summary>
    private double LongestStepOf(int variable)
    {
        const double OfTemperature = 0.03;
        const double OfOthers = 0.4;
        return variable == LogTemperature ? OfTemperature : OfOthers;
    }
}
