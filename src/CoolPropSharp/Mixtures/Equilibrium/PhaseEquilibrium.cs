namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds the state of a mixture at a given temperature and pressure: whether it is uniform, and if not, which two phases it
/// forms.
/// </summary>
/// <remarks>
/// Searches for other properties come back to the same conditions, so <see cref="TryFind"/> remembers its results. An object
/// belongs to one calculation and must not be shared between threads.
/// </remarks>
/// <param name="equation">The equation of the components.</param>
/// <param name="whole">The composition of the whole mixture.</param>
internal sealed class PhaseEquilibrium(IMixtureEquation equation, Composition whole)
{
    private readonly StabilityTest _stability = new(equation);
    private readonly PhaseSplit _split = new(equation, whole);
    private readonly Dictionary<(double Temperature, double Pressure), Result> _found = [];

    /// <summary>Finds the state with the lowest Gibbs energy.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="SolutionNotFoundException">
    /// The equation has no density for this pressure, or the mixture forms more than two phases.
    /// </exception>
    public StableState Find(double temperature, double pressure)
    {
        Result result = Examine(temperature, pressure);
        return result.State ?? throw NotFound(temperature, pressure, result.Problem!);
    }

    /// <summary>
    /// The same as <see cref="Find"/>, but returns null instead of an exception, and the same object for the same condition.
    /// </summary>
    public StableState? TryFind(double temperature, double pressure)
    {
        if (!_found.TryGetValue((temperature, pressure), out Result result))
        {
            result = Examine(temperature, pressure);
            _found.Add((temperature, pressure), result);
        }

        return result.State;
    }

    /// <summary>
    /// The same as <see cref="TryFind"/>, but it does not test whether a third phase is more stable than two that were found. This
    /// is enough to start another search from them, and saves up to half of the time. A uniform state is stable.
    /// </summary>
    /// <param name="uniform">The mixture as a single phase, with the most stable one of its densities.</param>
    public StableState? TryFindRoughly(UniformPhase uniform)
    {
        if (_stability.FindAnyBetterPhase(uniform) is not { } any)
        {
            return new StableState(uniform);
        }

        return (_split.Find(uniform, uniform, any) ?? SplitThoroughly(uniform)) is { } pair ? new StableState(pair) : null;
    }

    private Result Examine(double temperature, double pressure)
    {
        if (UniformStateAt(temperature, pressure) is { } uniform)
        {
            return Examine(uniform);
        }

        return FindWithoutUniformState(temperature, pressure) is { } phases
            ? FindMostStable(uniform: null, phases)
            : new Result("has no density as a single phase, and the two phases into which it splits were not found.");
    }

    /// <summary>The mixture as a single phase, stable or not, or null if the equation has no density for the pressure.</summary>
    private UniformPhase? UniformStateAt(double temperature, double pressure) =>
        new PhaseFactory(equation, temperature, pressure).MostStable(whole);

    private Result Examine(UniformPhase uniform)
    {
        // The split does not need the best phase to start with. Its result is tested again, so nothing is lost if it is no good.
        if (_stability.FindAnyBetterPhase(uniform) is not { } any)
        {
            return new Result(new StableState(uniform));
        }

        if (_split.Find(uniform, uniform, any) is { } quick && FindMostStable(uniform, quick) is { State: not null } result)
        {
            return result;
        }

        return SplitThoroughly(uniform) is { } pair
            ? FindMostStable(uniform, pair)
            : new Result("is not stable as a single phase, but the two phases into which it splits were not found.");
    }

    /// <summary>
    /// The split of a mixture that is not stable, or null if it is not found. The searches for a better phase go on to the lowest
    /// points that can be found.
    /// </summary>
    private PhasePair? SplitThoroughly(UniformPhase uniform) => _stability.FindBetterPhases(uniform)
        .Select(better => _split.Find(uniform, uniform, better))
        .FirstOrDefault(pair => pair is not null);

    /// <summary>
    /// Between two pressures, an equation may have neither a gas nor a liquid of the composition of the mixture, see
    /// <see cref="Isotherm.PressuresAtEnds"/>. The two phases that exist beside this gap also exist within it.
    /// </summary>
    private PhasePair? FindWithoutUniformState(double temperature, double pressure)
    {
        const double Beside = 1e-6;
        const double SmallestStep = 1e-3; // of ln p
        (double endOfGas, double startOfLiquid) = new Isotherm(equation.At(whole), temperature).PressuresAtEnds;
        double[] neighbours = [endOfGas * (1 - Beside), startOfLiquid * (1 + Beside)];
        return neighbours
            .Where(neighbour => neighbour > 0 && double.IsFinite(neighbour))
            .Select(neighbour =>
                UniformStateAt(temperature, neighbour) is { } uniform && Examine(uniform).State?.Pair is { } pair
                    ? Continuation.Follow(pair, Math.Log(neighbour), Math.Log(pressure), SmallestStep, SolveAt)
                    : null)
            .FirstOrDefault(pair => pair is not null);

        PhasePair? SolveAt(PhasePair near, double logPressure) =>
            _split.FindNear(near, temperature, Math.Exp(logPressure));
    }

    /// <summary>
    /// Two phases can be in equilibrium with each other, and still a third one is more stable than both. Then the mixture
    /// contains the third phase, and usually one of the others.
    /// </summary>
    /// <param name="uniform">The mixture as a single phase, or null if that does not exist.</param>
    /// <param name="pair">The two phases.</param>
    private Result FindMostStable(UniformPhase? uniform, PhasePair pair)
    {
        const int Attempts = 5;
        for (int i = 0; i < Attempts; i++)
        {
            if (_stability.FindAnyBetterPhase(pair) is not { } any)
            {
                return new Result(new StableState(pair));
            }

            PhasePair? better = _stability.FindBetterPhases(pair)
                .Append(any)
                .Select(third => ReplaceOnePhase(uniform, pair, third))
                .FirstOrDefault(candidate => candidate is not null);
            if (better is null)
            {
                break;
            }

            pair = better;
        }

        return new Result("forms more than two phases. Such states cannot be calculated.");
    }

    /// <summary>
    /// A frequent reason why phases are not found is that they do not exist in the equation. Far below its freezing point, for
    /// example, water that separates from a mixture would be a liquid that the equation does not have. How the search failed
    /// means nothing then.
    /// </summary>
    private SolutionNotFoundException NotFound(double temperature, double pressure, string problem)
    {
        string[] missing = [.. _stability.ComponentsWithoutLiquid(temperature, pressure).Select(component => component.Name)];
        return missing.Length == 0
            ? new SolutionNotFoundException($"At {temperature} K and {pressure} Pa the mixture {problem}")
            : new SolutionNotFoundException(
                $"No stable state with one or two phases was found at {temperature} K and {pressure} Pa. The equations have no "
                + $"liquid of these pure components at this temperature: {string.Join(", ", missing)}. So it is not known which "
                + $"phases the mixture forms.");
    }

    /// <summary>The best pair of the new phase and one of the others, or null if none is better than before.</summary>
    private PhasePair? ReplaceOnePhase(UniformPhase? uniform, PhasePair pair, UniformPhase third) =>
        new[] { pair.Liquid, pair.Vapour }
            .Select(phase => _split.Find(uniform, phase, third))
            .Where(candidate => candidate?.ReducedGibbsEnergy < pair.ReducedGibbsEnergy)
            .MinBy(candidate => candidate!.ReducedGibbsEnergy);

    /// <summary>A state, or the reason why none was found: the end of a sentence that begins with "the mixture".</summary>
    private readonly record struct Result(StableState? State, string? Problem)
    {
        public Result(StableState state)
            : this(state, null)
        {
        }

        public Result(string problem)
            : this(null, problem)
        {
        }
    }
}
