namespace CoolPropSharp.Mixtures.Equilibrium.Diagram;

/// <summary>Calculates the bubble curve and the dew curve of a binary mixture at one temperature or pressure.</summary>
/// <remarks>
/// The curve of the tie lines begins at a pure component where it boils. Usually it leads to the other one. If it ends elsewhere, a second
/// curve can begin there. If there is still a gap, or if neither component boils at this condition, a state with two phases is searched and
/// the curve is followed in both directions. <see cref="TieLineChecks"/> then decides which points are kept.
/// </remarks>
/// <param name="equation">The equation of the two components.</param>
/// <param name="known">The temperature or the pressure of the diagram.</param>
/// <param name="checksLimits">Whether states outside of the range of the equation are refused.</param>
internal sealed class PhaseDiagramBuilder(IMixtureEquation equation, KnownCondition known, bool checksLimits)
{
    private readonly TieLineCurve _curve = new(equation, known);

    /// <summary>Calculates the diagram.</summary>
    /// <exception cref="OutOfRangeException">The temperature or the pressure is outside the range of the equations.</exception>
    /// <exception cref="SolutionNotFoundException">No composition has two phases at this condition.</exception>
    public PhaseDiagram Build()
    {
        ThrowIfOutOfRange();
        TieLine? withoutFirst = StartWithTraceOf(0);
        TieLine? withoutSecond = StartWithTraceOf(1);
        bool hasBothEnds = withoutFirst is not null && withoutSecond is not null;
        var tracer = new TieLineTracer(_curve, line => IsInRange(line, hasBothEnds));
        List<PhaseDiagramCurve> curves = FindAll(tracer, FromPureComponents(tracer, withoutFirst, withoutSecond));
        return curves.Count > 0
            ? new PhaseDiagram(
                known.IsTemperature ? Property.Temperature : Property.Pressure, known.Value, [.. curves.OrderBy(PositionOf)])
            : throw new SolutionNotFoundException(
                $"No composition with liquid and vapour was found at {known.Value} {(known.IsTemperature ? "K" : "Pa")}. This may be "
                + $"above all critical points or very close to one.");

        static double PositionOf(PhaseDiagramCurve curve) =>
            curve.Points[0].Liquid[0] + curve.Points[0].Vapour[0] + curve.Points[^1].Liquid[0] + curve.Points[^1].Vapour[0];
    }

    /// <summary>
    /// Takes the stable parts of the known curves. As long as there is nothing, or a gap, it also looks for two phases at compositions
    /// that are not covered yet.
    /// </summary>
    private List<PhaseDiagramCurve> FindAll(TieLineTracer tracer, List<TieLineSequence> sequences)
    {
        double[] fractions = [0.5, 0.3, 0.7, 0.15, 0.85, 0.05, 0.95];
        var checks = new TieLineChecks(equation, _curve);
        List<PhaseDiagramCurve> curves = [.. sequences.SelectMany(checks.StableParts)];
        foreach (double fraction in fractions)
        {
            if (curves.Count > 0 && !curves.Any(curve => IsGap(curve.Start) || IsGap(curve.End)))
            {
                break;
            }

            if (!curves.Any(curve => curve.Covers(fraction))
                && FindTwoPhases(fraction) is { } inside
                && !sequences.Any(sequence => sequence.Contains(inside)))
            {
                TieLineSequence sequence = FollowBothWays(tracer, inside);
                sequences.Add(sequence);
                curves.AddRange(checks.StableParts(sequence));
            }
        }

        return curves;

        static bool IsGap(PhaseDiagramEnd end) => end is PhaseDiagramEnd.ThirdPhase or PhaseDiagramEnd.NotCalculated;
    }

    private List<TieLineSequence> FromPureComponents(TieLineTracer tracer, TieLine? withoutFirst, TieLine? withoutSecond)
    {
        List<TieLineSequence> curves = [];
        if (withoutFirst is not null && _curve.Tangent(withoutFirst, RisingFractionAt(withoutFirst)) is { } towardsFirst)
        {
            TieLineTrace trace = tracer.Follow(withoutFirst, towardsFirst, withoutSecond);
            curves.Add(new TieLineSequence(trace.Points, PhaseDiagramEnd.PureComponent, trace.End));
            if (trace.End == PhaseDiagramEnd.PureComponent)
            {
                return curves;
            }
        }

        if (withoutSecond is not null
            && _curve.Tangent(withoutSecond, RisingFractionAt(withoutSecond))?.Reversed() is { } towardsSecond)
        {
            TieLineTrace trace = tracer.Follow(withoutSecond, towardsSecond, target: null);
            curves.Add(new TieLineSequence([.. trace.Points.Reverse()], trace.End, PhaseDiagramEnd.PureComponent));
        }

        return curves;
    }

    private TieLineSequence FollowBothWays(TieLineTracer tracer, TieLine inside)
    {
        if (_curve.Tangent(inside, TieLine.FractionOfX) is not { } rising)
        {
            return new TieLineSequence([inside], PhaseDiagramEnd.NotCalculated, PhaseDiagramEnd.NotCalculated);
        }

        TieLineTrace after = tracer.Follow(inside, rising, target: null);
        TieLineTrace before = tracer.Follow(inside, rising.Reversed(), target: null);
        return new TieLineSequence([.. before.Points.Skip(1).Reverse(), .. after.Points], before.End, after.End);
    }

    /// <summary>The coordinate that surely rises with the first component: its fraction in the phase that has more of it.</summary>
    private static int RisingFractionAt(TieLine line) =>
        line.X.Amounts[0] > line.Y.Amounts[0] ? TieLine.FractionOfX : TieLine.FractionOfY;

    /// <summary>
    /// The boiling point of one component with a trace of the other one, or null if the component does not boil at this condition.
    /// </summary>
    /// <param name="trace">Index of the component of which there is a trace.</param>
    private TieLine? StartWithTraceOf(int trace)
    {
        IMixtureEquation pure = equation.Among([1 - trace]);
        var composition = new Composition(1);
        return new QualityFlash(pure, composition).TryFindWithEveryEffort(known, quality: 0) is { } boiling
            && !IsRefused(pure.At(composition).Limits, boiling.Temperature)
                ? StartFrom(boiling, trace)
                : null;
    }

    /// <summary>
    /// The first point of the curve behind a pure component. The smallest trace is the best, but not every equation allows it: that of
    /// ammonia and water contains a broken power of the fraction, so that the direction of the curve is not defined in the pure water.
    /// </summary>
    private TieLine? StartFrom(PhasePair boiling, int trace)
    {
        const double SizeOfGoodStep = 0.01;
        double[] amounts = [1e-9, 1e-6, 1e-4, 1e-3];
        return amounts
            .Select(amount => TieLine.WithTrace(equation, known, boiling, trace, amount))
            .OfType<TieLine>()
            .Select(guess => _curve.Improve(guess, RisingFractionAt(guess)))
            .OfType<TieLine>()
            .FirstOrDefault(line => _curve.Tangent(line, RisingFractionAt(line)) is { } rising
                && _curve.StepFrom(line, trace == 0 ? rising : rising.Reversed(), size: 1)?.Size > SizeOfGoodStep);
    }

    /// <summary>Two phases in equilibrium, one of which has a given composition, or null.</summary>
    /// <param name="fraction">Mole fraction of the first component.</param>
    private TieLine? FindTwoPhases(double fraction)
    {
        var flash = new QualityFlash(equation, new Composition(fraction, 1 - fraction));
        return (flash.TryFind(known, quality: 0) ?? flash.TryFind(known, quality: 1)) is { } pair
            && _curve.Improve(TieLine.From(equation, known, pair), TieLine.FractionOfX) is { } line
            && IsInRange(line, hasBothEnds: false)
                ? line
                : null;
    }

    private void ThrowIfOutOfRange()
    {
        string name = known.IsTemperature ? "temperature" : "pressure";
        if (!double.IsFinite(known.Value) || known.Value <= 0)
        {
            throw new OutOfRangeException($"A phase diagram needs a positive {name}, not {known.Value}.");
        }

        MixtureLimits limits = equation.At(new Composition(0.5, 0.5)).Limits;
        if (known.IsTemperature && IsRefused(limits, known.Value))
        {
            throw new OutOfRangeException(
                $"The equations are valid from {limits.MinimumTemperature} K to {limits.MaximumTemperature} K, but the temperature is "
                + $"{known.Value} K.");
        }
    }

    /// <summary>
    /// Whether the curve may go to a point. A curve that will not end at a pure component would never end by itself in the cold.
    /// Otherwise the limit is far below the lowest temperature, as in <see cref="QualityFlash"/>, because components can boil below it.
    /// </summary>
    private bool IsInRange(TieLine line, bool hasBothEnds)
    {
        const double ShareWithBothEnds = 0.5;
        const double SmallestAmount = 1e-100; // An even smaller solubility occurs only close to 0 K, and is a number without a meaning.
        MixtureLimits limits = line.X.Mixture.Limits;
        double lowest = hasBothEnds ? ShareWithBothEnds * limits.MinimumTemperature : limits.MinimumTemperature;
        return line.X.Amounts.Concat(line.Y.Amounts).All(amount => amount > SmallestAmount)
            && !IsRefused(limits, line.Temperature)
            && (known.IsTemperature ? line.Pressure <= limits.MaximumPressure : line.Temperature >= lowest);
    }

    private bool IsRefused(MixtureLimits limits, double temperature) => checksLimits && limits.IsTemperatureEnforced
        && !(temperature >= limits.MinimumTemperature && temperature <= limits.MaximumTemperature);
}
