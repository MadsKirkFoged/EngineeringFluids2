namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds liquid and vapour in equilibrium when the vapour quality is given together with the temperature or the pressure. A
/// quality of 0 gives the bubble point, and 1 the dew point.
/// </summary>
/// <remarks>
/// <see cref="QualityCandidates"/> finds solutions of the equations of equilibrium. This class chooses among them and makes sure
/// that no other phase is more stable.
/// </remarks>
internal sealed class QualityFlash
{
    /// <summary>
    /// The lighter one of two liquids is denser than this. In units of the density that divides gas from liquid.
    /// </summary>
    private const double DensestVapour = 2;

    /// <summary>From this quality on, a mixture is rather a gas that condenses than a liquid that boils.</summary>
    private const double MostlyVapour = 0.5;

    /// <summary>One more reason why a state is not found. This is so for the dew point of many cold mixtures with water.</summary>
    private const string MissingLiquid =
        "Or a component would condense almost pure, but is so far below its freezing point that its equation has no liquid.";

    private readonly EquilibriumSolver _solver;
    private readonly QualityCandidates _candidates;
    private readonly StabilityTest _stability;
    private readonly IMixtureEquation _equation;
    private readonly MixtureLimits _limits;

    /// <param name="equation">The equation of the components.</param>
    /// <param name="whole">The composition of the whole mixture.</param>
    public QualityFlash(IMixtureEquation equation, Composition whole)
    {
        _equation = equation;
        _limits = equation.At(whole).Limits;
        _solver = new EquilibriumSolver(equation, whole);
        _candidates = new QualityCandidates(equation, whole, _solver);
        _stability = new StabilityTest(equation);
    }

    /// <summary>
    /// The states at known temperature and pressure. A caller that needs them should use this object, because it remembers those
    /// that were found here.
    /// </summary>
    public PhaseEquilibrium Equilibrium => _candidates.Equilibrium;

    /// <summary>Finds the pressure.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="quality">Amount of vapour divided by total amount, from 0 to 1.</param>
    /// <exception cref="SolutionNotFoundException">There is no such state, or it is not stable.</exception>
    public PhasePair AtTemperature(double temperature, double quality) =>
        FindWithEveryEffort(KnownCondition.OfTemperature(temperature), quality)
        ?? throw new SolutionNotFoundException(
            $"No liquid and vapour with a quality of {quality} were found at {temperature} K. The temperature may be above "
            + $"the highest one at which this mixture boils, or the pressure above {MaximumPressure} Pa, where the search ends. "
            + $"{MissingLiquid}");

    /// <summary>Finds the temperature.</summary>
    /// <param name="pressure">In Pa.</param>
    /// <param name="quality">Amount of vapour divided by total amount, from 0 to 1.</param>
    /// <exception cref="SolutionNotFoundException">There is no such state, or it is not stable.</exception>
    public PhasePair AtPressure(double pressure, double quality) =>
        FindWithEveryEffort(KnownCondition.OfPressure(pressure), quality)
        ?? throw new SolutionNotFoundException(
            $"No liquid and vapour with a quality of {quality} were found at {pressure} Pa. The pressure may be above the "
            + $"highest one at which this mixture boils, or the temperature below {LowestTestableTemperature:G4} K, where the "
            + $"equations have no meaning. {MissingLiquid}");

    /// <summary>
    /// Finds dew points at which a phase envelope can start. The first one has the liquid that is made of the heavy components
    /// of the mixture. If another phase is more stable there, its dew point follows. In a natural gas at a low temperature,
    /// this would be almost pure carbon dioxide or water.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    public IEnumerable<PhasePair> FindDewPoints(double pressure)
    {
        KnownCondition known = KnownCondition.OfPressure(pressure);
        if (FindLiquidAndVapour(known, quality: 1) is not { } usual)
        {
            yield break;
        }

        yield return usual;
        if (FindMoreStable(usual, known, quality: 1) is { } stable && stable != usual)
        {
            yield return stable;
        }
    }

    /// <summary>
    /// Finds the state, or returns null instead of an exception. Searches ask for many states that do not exist, so this method
    /// gives up earlier than the others.
    /// </summary>
    /// <param name="known">The temperature or the pressure.</param>
    /// <param name="quality">Amount of vapour divided by total amount, from 0 to 1.</param>
    public PhasePair? TryFind(KnownCondition known, double quality) => NullIfNotFound(() => Find(known, quality));

    /// <summary>The same as <see cref="TryFind"/>, but it gives up as late as the methods that throw an exception.</summary>
    /// <inheritdoc cref="TryFind"/>
    public PhasePair? TryFindWithEveryEffort(KnownCondition known, double quality) =>
        NullIfNotFound(() => FindWithEveryEffort(known, quality));

    private static PhasePair? NullIfNotFound(Func<PhasePair?> find)
    {
        try
        {
            return find();
        }
        catch (SolutionNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether two phases in equilibrium are the real state of the mixture: both have the right density, and no third phase is
    /// more stable.
    /// </summary>
    public bool IsRealState(PhasePair pair) =>
        IsPossible(pair, KnownCondition.OfPressure(pair.Pressure)) && IsStable(pair);

    /// <inheritdoc cref="QualityCandidates.ChangeQuality"/>
    public PhasePair? ChangeQuality(PhasePair start, KnownCondition known, double quality) =>
        _candidates.ChangeQuality(start, known, quality);

    /// <exception cref="SolutionNotFoundException">Only unstable states were found.</exception>
    private PhasePair? FindWithEveryEffort(KnownCondition known, double quality)
    {
        try
        {
            return Find(known, quality) ?? FindNearCriticalPoint(known, quality);
        }
        catch (SolutionNotFoundException)
        {
            // Close to the critical point, the usual search can end at a meaningless state in the cold.
            if (FindNearCriticalPoint(known, quality) is { } found)
            {
                return found;
            }

            throw;
        }
    }

    private PhasePair? Find(KnownCondition known, double quality)
    {
        PhasePair? result = FindLiquidAndVapour(known, quality);
        if (!known.IsTemperature && quality < MostlyVapour && result is not null
            && new FirstBoiling(_solver).FindColder(result) is { } colder
            && IsPossible(colder, known) && !IsExtremelyCold(colder) && IsStable(colder))
        {
            return colder;
        }

        return result is null
            ? null
            : FindMoreStable(result, known, quality)
            ?? FindOtherPhases(known, quality)
            ?? throw new SolutionNotFoundException(
                $"Liquid and vapour with a quality of {quality} would be in equilibrium at {result.Temperature} K and "
                + $"{result.Pressure} Pa, but a third phase is more stable there. Such states cannot be calculated.");
    }

    /// <summary>
    /// Another phase can be more stable than the two that were found, for example another liquid. Then the mixture really forms
    /// this one at the same temperature and pressure, in another amount.
    /// </summary>
    /// <returns>The two most stable phases with the wanted quality, or null if they are not found.</returns>
    private PhasePair? FindMoreStable(PhasePair pair, KnownCondition known, double quality)
    {
        const int Attempts = 4;
        PhasePair? now = pair;
        for (int i = 0; i < Attempts; i++)
        {
            if (_stability.FindBetterPhases(now).FirstOrDefault() is not { } better)
            {
                return now;
            }

            now = Equilibrium.TryFind(now.Temperature, now.Pressure)?.Pair is { } stable
                ? ChangeQuality(stable, known, quality)
                : ReplaceOne(now, better, known);
            if (now is null || !IsPossible(now, known) || (HasThinVapour(pair) && !HasThinVapour(now)))
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>
    /// If there are three phases, the more stable one can take the place of the liquid or of the vapour. This finds the dew point
    /// at which it is the first liquid that forms.
    /// </summary>
    private PhasePair? ReplaceOne(PhasePair pair, UniformPhase better, KnownCondition known)
    {
        bool isLiquid = better.Density > better.Mixture.DensityBetweenGasAndLiquid;
        (UniformPhase liquid, UniformPhase vapour) = isLiquid ? (better, pair.Vapour) : (pair.Liquid, better);
        double[] logRatios = new PhasePair(pair.LogRatios, pair.Quality, liquid, vapour).LogRatiosFromFugacities;
        return _solver.CreateStart(pair.Temperature, pair.Pressure, pair.Quality, logRatios) is { } start
            ? _candidates.Improve(start, known)
            : null;
    }

    /// <summary>
    /// If there are three phases where the wanted state was expected, it can exist at another pressure. Often it consists of two
    /// liquids then, which separate before there is a vapour.
    /// </summary>
    /// <returns>Two stable phases, if possible with a vapour, or null if none are found.</returns>
    private PhasePair? FindOtherPhases(KnownCondition known, double quality)
    {
        // The same state is found from many starts. Without its last digits, it is examined once only.
        PhasePair[] stable = [.. _candidates.FromInside(known, quality)
            .OfType<PhasePair>()
            .DistinctBy(pair => (float)known.OtherOf(pair))
            .Where(pair => HasThinVapour(pair) ? !IsDoubtful(pair, known) : IsAllowedAsDense(pair))
            .Where(pair => IsPossible(pair, known) && IsStable(pair))];
        return stable.FirstOrDefault(HasThinVapour) ?? stable.FirstOrDefault();
    }

    /// <summary>
    /// Two dense phases occur up to the highest pressures. They are taken only where the equation is valid.
    /// </summary>
    private bool IsAllowedAsDense(PhasePair pair) => pair.Pressure <= MaximumPressure;

    /// <summary>
    /// Whether no third phase is more stable. Both phases have the same tangent plane, so it is enough to test one.
    /// </summary>
    private bool IsStable(PhasePair pair) => _stability.IsStable(pair);

    /// <summary>
    /// Finds two phases in equilibrium. There can be several solutions, and the first ones are often not the best. A doubtful
    /// vapour is still better than two dense phases.
    /// </summary>
    private PhasePair? FindLiquidAndVapour(KnownCondition known, double quality)
    {
        PhasePair? firstDoubtful = null;
        PhasePair? firstDense = null;
        foreach (PhasePair pair in _candidates.All(known, quality).Where(pair => IsPossible(pair, known)))
        {
            if (!HasThinVapour(pair))
            {
                firstDense ??= IsAllowedAsDense(pair) ? pair : null;
            }
            else if (!IsDoubtful(pair, known))
            {
                return pair;
            }
            else
            {
                firstDoubtful ??= pair;
            }
        }

        return firstDoubtful ?? firstDense;
    }

    /// <summary>
    /// Just below the critical point, a mixture has two phases in such a narrow range that the usual searches miss it. This is
    /// the last resort, because it takes several times as long.
    /// </summary>
    /// <returns>A stable state, or null.</returns>
    private PhasePair? FindNearCriticalPoint(KnownCondition known, double quality)
    {
        return Attempts().FirstOrDefault(pair => pair is not null && IsLiquidWithVapour(pair, known) && IsStable(pair));

        IEnumerable<PhasePair?> Attempts()
        {
            yield return _candidates.FromOtherBorder(known, quality);
            foreach (double part in new[] { 0.97, 0.85 })
            {
                yield return FollowFrom(known with { Value = part * known.Value }, known, quality);
            }
        }
    }

    /// <summary>
    /// Finds a state further away from the critical point, which is easier, and follows it to the wanted temperature or
    /// pressure while its quality stays the same.
    /// </summary>
    private PhasePair? FollowFrom(KnownCondition easier, KnownCondition known, double quality) =>
        _candidates.All(easier, quality)
            .FirstOrDefault(pair => IsLiquidWithVapour(pair, easier)) is { } start
                ? _candidates.ChangeCondition(start, known)
                : null;

    /// <summary>Whether a pair is what is usually meant by liquid and vapour, and nothing speaks against it.</summary>
    private bool IsLiquidWithVapour(PhasePair pair, KnownCondition known) =>
        IsPossible(pair, known) && HasThinVapour(pair) && !IsDoubtful(pair, known);

    /// <summary>
    /// Whether the search has not ended at two equal phases, at a density that has no meaning, or too far in the cold.
    /// </summary>
    private bool IsPossible(PhasePair pair, KnownCondition known) =>
        !pair.IsTrivial
        && (known.IsTemperature || pair.Temperature > LowestTestableTemperature)
        && pair.Liquid.MassDensity > pair.Vapour.MassDensity
        && new PhaseFactory(_equation, pair.Temperature, pair.Pressure) is var phases
        && phases.Confirms(pair.Liquid)
        && phases.Confirms(pair.Vapour);

    /// <summary>
    /// If the temperature is not given, a warmer solution is preferred to one in extreme cold and to one where the equation has
    /// no liquid of a component.
    /// </summary>
    private bool IsDoubtful(PhasePair pair, KnownCondition known) =>
        !known.IsTemperature && (IsExtremelyCold(pair) || !_stability.KnowsAllLiquids(pair.Vapour));

    /// <summary>
    /// At a low pressure, a mixture boils below the average of the triple points. But so far below it, the equations mean little.
    /// </summary>
    private bool IsExtremelyCold(PhasePair pair) => pair.Temperature < _candidates.LowestTemperature;

    /// <summary>Whether the lighter phase is not another liquid.</summary>
    private static bool HasThinVapour(PhasePair pair) =>
        pair.Vapour.Density < DensestVapour * pair.Vapour.Mixture.DensityBetweenGasAndLiquid;

    /// <summary>
    /// In K. Below it, nobody can tell whether a state is stable. In the equation of carbon dioxide with helium, for example,
    /// even a thin gas gets an infinitely low Gibbs energy.
    /// </summary>
    private double LowestTestableTemperature => 0.25 * _limits.MinimumTemperature;

    /// <summary>In Pa.</summary>
    private double MaximumPressure => _limits.MaximumPressure;
}
