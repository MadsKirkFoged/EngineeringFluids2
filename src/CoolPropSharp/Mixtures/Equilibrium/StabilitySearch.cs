using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// All searches of a <see cref="StabilityTest"/> for one mixture. Each one leaves a trail, so that no other one walks the same way
/// again.
/// </summary>
/// <remarks>
/// Most searches end at a phase that is not better than the mixture. They are stopped as soon as this is known: when they meet the
/// trail of an earlier one, or when they come back to a phase that is there already. If the only question is whether there is a
/// better phase, they also stop where the next minimum lies too high, unless a component is very cold. A complete search always
/// goes on: now and then it jumps from there to a much better phase.
/// </remarks>
internal sealed class StabilitySearch
{
    /// <summary>No phase is so stable. Such a number comes from a density at which the equation has no meaning.</summary>
    private const double LowestDistance = -1000;

    private readonly IMixtureEquation _equation;
    private readonly UniformPhase[] _present;
    private readonly UniformPhase _mixture;
    private readonly bool _isAnyEnough;
    private readonly bool _givesUpEarly;
    private readonly double[] _reference;
    private readonly PhaseFactory _phases;
    private readonly List<UniformPhase> _trails;

    /// <param name="equation">The equation of the components.</param>
    /// <param name="present">
    /// All phases that are there already: the mixture, or two phases in equilibrium. All have the same tangent plane, so the first
    /// one is tested in place of all.
    /// </param>
    /// <param name="isAnyEnough">
    /// Whether the only question is if there is a better phase. Then a search ends with the first one, and it usually does not
    /// follow a way that seems to lead nowhere. Otherwise it goes on to the lowest point.
    /// </param>
    public StabilitySearch(IMixtureEquation equation, UniformPhase[] present, bool isAnyEnough)
    {
        _equation = equation;
        _present = present;
        _mixture = present[0];
        _isAnyEnough = isAnyEnough;
        _reference = _mixture.LogReducedFugacities;
        _phases = new PhaseFactory(equation, _mixture.Point.Temperature, _mixture.Point.Pressure);

        // The liquid of a very cold component may be missing among the starting points, see LiquidRichIn. Then only a jump on such
        // a way may find it.
        _givesUpEarly = isAnyEnough && !Enumerable.Range(0, equation.Components.Length).Any(IsVeryCold);

        // A search that comes close to one of these phases ends there. It is a minimum with the distance zero.
        _trails = [.. present.Where(phase => TrialPoint.Of(phase, _reference).IsFirm)];
    }

    /// <summary>The better phases that are found from these starting points.</summary>
    public IEnumerable<UniformPhase> From(IEnumerable<UniformPhase?> startingPoints) => startingPoints
        .OfType<UniformPhase>()
        .Select(FindBetterPhase)
        .OfType<UniformPhase>();

    /// <summary>The kinds of phases that might form. A null stands for one that cannot exist at this pressure.</summary>
    public IEnumerable<UniformPhase?> StartingPoints()
    {
        Composition z = _mixture.Composition;
        double[] logRatios = WilsonEstimate.LogRatios(_equation, _phases.Temperature, _phases.Pressure);
        yield return _phases.Create(Amounts(i => z[i] * Math.Exp(logRatios[i])), Side.Gas);
        yield return _phases.Create(Amounts(i => z[i] * Math.Exp(-logRatios[i])), Side.Liquid);

        // An ideal gas with the fugacities of the mixture. The first gas above is made from the composition of the mixture.
        // If this is one of two liquids and consists of a heavy component, there is no such gas.
        yield return _phases.Create(Amounts(i => Math.Exp(_reference[i])), Side.Gas);

        if (DirectionOfDecay() is { } direction)
        {
            yield return _phases.FollowOrCreate(_mixture, Amounts(i => z[i] + direction[i]));
            yield return _phases.FollowOrCreate(_mixture, Amounts(i => z[i] - direction[i]));
        }

        foreach (int component in Enumerable.Range(0, z.Count).OrderByDescending(i => Math.Abs(logRatios[i])))
        {
            yield return _phases.Create(StabilityTest.AlmostPure(component, z), Side.Liquid);
            if (IsVeryCold(component) && _phases.LacksLiquid(StabilityTest.AlmostPure(component, z)))
            {
                foreach (UniformPhase phase in _present)
                {
                    yield return LiquidRichIn(component, phase.Composition);
                }
            }
        }

        double[] Amounts(Func<int, double> amountOf) => [.. Enumerable.Range(0, z.Count).Select(amountOf)];
    }

    /// <summary>Liquids whose composition lies between those of two phases.</summary>
    public IEnumerable<UniformPhase?> LiquidsBetween(UniformPhase one, UniformPhase other)
    {
        double[] shares = [0.25, 0.5, 0.75];
        return shares.Select(share => _phases.Create(
            [.. one.Composition.Zip(other.Composition, (x, y) => (1 - share) * x + share * y)], Side.Liquid));
    }

    /// <summary>Whether a component would be solid. Water melts at 0.42 times its critical temperature.</summary>
    private bool IsVeryCold(int component)
    {
        const double Cold = 0.42;
        return _phases.Temperature < Cold * _equation.Components[component].CriticalTemperature;
    }

    /// <summary>
    /// Far below its freezing point, the equation of water has no liquid any more. But it still has one of water with
    /// enough of the other components, and such a liquid can be more stable than the mixture.
    /// </summary>
    /// <param name="component">The component whose own liquid is missing.</param>
    /// <param name="others">The phase from which the other components are taken.</param>
    /// <returns>The liquid with the least of the other components, or null if there is none.</returns>
    private UniformPhase? LiquidRichIn(int component, Composition others)
    {
        double[] partsOfMixture = [0.1, 0.25, 0.5, 1]; // for one mole of the component
        return partsOfMixture
            .Select(part => _phases.Create(StabilityTest.With(component, part, others), Side.Liquid))
            .FirstOrDefault(phase => phase?.Density > phase?.Mixture.DensityBetweenGasAndLiquid);
    }

    /// <returns>
    /// A better phase, or null if the search ends at one that is not better, or at one that is known already.
    /// </returns>
    private UniformPhase? FindBetterPhase(UniformPhase start)
    {
        List<UniformPhase> trail = [];
        UniformPhase? found = GoDownhill(start, trail);
        _trails.AddRange(trail);
        return found;
    }

    /// <summary>
    /// Goes downhill from a starting point: first by substitution, which gives even the smallest fractions their right
    /// size at once, and if this is slow, by minimisation.
    /// </summary>
    /// <param name="start">The starting point.</param>
    /// <param name="trail">All phases on the way are added to it.</param>
    /// <returns>
    /// The lowest point, or null if it is not better than the mixture or if the search meets the trail of an earlier one. A
    /// search can end at a density that has no meaning. Then the last better phase on the way is returned.
    /// </returns>
    private UniformPhase? GoDownhill(UniformPhase start, List<UniformPhase> trail)
    {
        const int Substitutions = 6;
        UniformPhase now = start;
        for (int i = 0; i < Substitutions; i++)
        {
            if (IsKnown(now))
            {
                return null;
            }

            trail.Add(now);
            if (_isAnyEnough && IsBetter(now))
            {
                return now;
            }

            if (IsReturning(now) || (_givesUpEarly && TrialPoint.Of(now, _reference).StaysAboveZero))
            {
                return null;
            }

            UniformPhase? next = Substitute(now);
            if (next is not null && LeadsToKnown(now, next))
            {
                return null;
            }

            if (next is null || !IsLower(next, now))
            {
                break;
            }

            now = next;
        }

        now = Minimise(now);
        trail.Add(now);
        return IsKnown(now) ? null : trail.LastOrDefault(IsBetter);
    }

    private double DistanceOf(UniformPhase phase) => StabilityTest.DistanceOf(phase, _reference);

    private bool IsBetter(UniformPhase phase) =>
        DistanceOf(phase) < StabilityTest.SmallestDistance && _phases.Confirms(phase);

    private bool IsLower(UniformPhase next, UniformPhase now) =>
        DistanceOf(next) is var distance && distance > LowestDistance && distance < DistanceOf(now);

    /// <summary>Whether an earlier search came by here.</summary>
    private bool IsKnown(UniformPhase now) => _trails.Any(earlier => IsSimilar(now, earlier));

    /// <summary>
    /// Whether a step leads down to the trail of an earlier search. This only needs the distances of the other phases, so the
    /// fugacities of the next one do not have to be calculated.
    /// </summary>
    private bool LeadsToKnown(UniformPhase now, UniformPhase next) =>
        _trails.Any(earlier => IsSimilar(next, earlier) && DistanceOf(earlier) < DistanceOf(now));

    /// <summary>
    /// At a minimum, ln f_i differs from the reference by the same number for every component. Returns a phase with the
    /// amounts for which that would be so if ln phi_i did not change.
    /// </summary>
    private UniformPhase? Substitute(UniformPhase now)
    {
        double[] logAmounts =
            [.. now.LogCoefficients.Select((coefficient, i) => _reference[i] - coefficient)];
        double largest = logAmounts.Max();
        return _phases.FollowOrCreate(now, [.. logAmounts.Select(value => Math.Exp(value - largest))]);
    }

    private UniformPhase Minimise(UniformPhase start)
    {
        const double Radius = 0.5;
        return TrustRegion.Minimise(
            new TrialPoint([.. start.Composition], start, _reference),
            Evaluate,
            point => point.IsMinimum || IsReturning(point.Phase),
            Radius).Phase;

        // The search must not go beyond the end of a liquid. What it finds there is no phase and is rejected, but later searches that
        // come by would take the place for a known one and stop. Then an unstable mixture would seem to be stable.
        TrialPoint? Evaluate(TrialPoint last, double[] amounts)
        {
            return _phases.Follow(last.Phase, amounts, isStrict: true) is { } phase && DistanceOf(phase) > LowestDistance
                ? new TrialPoint(amounts, phase, _reference)
                : null;
        }
    }

    /// <summary>
    /// Whether a search comes back to the mixture itself. There the distance has a minimum of zero, unless
    /// <see cref="DirectionOfDecay"/> has found a way down.
    /// </summary>
    private bool IsReturning(UniformPhase now)
    {
        const double Close = 1e-3;
        return SeparationOf(now, _mixture) < Close && DistanceOf(now) > 0;
    }

    /// <summary>Whether two phases are so much alike that the same minimum is found from both.</summary>
    private static bool IsSimilar(UniformPhase one, UniformPhase other)
    {
        const double Close = 0.02;
        return SeparationOf(one, other) < Close;
    }

    /// <summary>How different the compositions and densities of two phases are, from 0 to about 1.</summary>
    private static double SeparationOf(UniformPhase one, UniformPhase other)
    {
        double sum = Square(Math.Sqrt(one.Density / other.Density) - 1);
        for (int i = 0; i < one.Composition.Count; i++)
        {
            sum += Square(Math.Sqrt(one.Composition[i]) - Math.Sqrt(other.Composition[i]));
        }

        return Math.Sqrt(sum);

        static double Square(double x) => x * x;
    }

    /// <summary>
    /// If already a tiny change of the composition lowers the Gibbs energy, returns such a change. This is so inside of
    /// the spinodal, and no other phase has to be known. Close to it, a larger change can lead over a low barrier.
    /// </summary>
    private double[]? DirectionOfDecay()
    {
        const double WeakResistance = 0.1; // An ideal gas has 1.
        const double Tiny = 0.01; // The largest change of an amount, divided by this amount.
        const double OverBarrier = 0.3;
        SymmetricEigensystem axes = SymmetricEigensystem.Of(TrialPoint.Of(_mixture, _reference).ScaledCurvature);
        double resistance = axes.Values[axes.Smallest];
        if (resistance > WeakResistance)
        {
            return null;
        }

        Composition z = _mixture.Composition;
        double[] axis = axes.Vector(axes.Smallest);
        double longest = Enumerable.Range(0, z.Count).Max(i => Math.Abs(axis[i]) / Math.Sqrt(z[i]));
        double size = resistance < 0 ? Tiny : OverBarrier;
        return [.. axis.Select((part, i) => size / longest * Math.Sqrt(z[i]) * part)];
    }
}
