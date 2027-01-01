using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds the state of a mixture when the temperature or the pressure is given together with a density, an enthalpy, an
/// entropy, an internal energy or a mass quality.
/// </summary>
/// <remarks>
/// Three attempts follow each other. The mixture may be uniform. If it is not certainly stable then, it consists of two
/// phases, whose amounts are varied until the property is right. If that fails, for example close to a critical point, a
/// search over the whole range of pressures or temperatures finds the state.
/// </remarks>
/// <param name="equation">The equation of the components.</param>
/// <param name="whole">The composition of the whole mixture.</param>
/// <param name="uniform">Finds the uniform states of this mixture. All calculations for the mixture can share it.</param>
internal sealed class PropertyFlash(IMixtureEquation equation, Composition whole, UniformFlash uniform)
{
    /// <summary>The largest error of a property, relative to its value plus 1 in its unit.</summary>
    private const double Tolerance = 1e-8;

    /// <summary>In Pa. The search over the whole range of pressures starts here.</summary>
    private const double LowestPressure = 1;

    /// <summary>
    /// Times the highest pressure at which the equation is valid. Phases beyond that mean nothing, and a search would follow
    /// them without end.
    /// </summary>
    private const double LargestExtrapolation = 10;

    /// <summary>The qualities of the boiling liquid and of the condensing vapour.</summary>
    private static readonly double[] s_saturatedQualities = [0, 1];

    private readonly IMixtureAtComposition _mixture = equation.At(whole);
    private readonly UniformFlash _uniform = uniform;
    private readonly EquilibriumSolver _solver = new(equation, whole);
    private readonly PhaseSplit _split = new(equation, whole);
    private readonly StabilityTest _stability = new(equation);
    private readonly QualityFlash _quality = new(equation, whole);

    /// <summary>Finds the pressure and the phases.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="property">Molar density, enthalpy, entropy or internal energy, or the mass quality.</param>
    /// <param name="value">Its value.</param>
    /// <remarks>
    /// The enthalpy and the internal energy of a liquid rise again under high pressure. So a compressed liquid can have the
    /// same value as a boiling mixture. The same holds for the entropy if high pressure dissolves two liquids in each other,
    /// such as water and decane. The state with the lower pressure is returned.
    /// </remarks>
    /// <exception cref="SolutionNotFoundException">There is no such state.</exception>
    public StableState AtTemperature(double temperature, Property property, double value) =>
        TryFindAtTemperature(temperature, property, value) ?? throw NotFoundAt(temperature, property, value);

    /// <summary>
    /// The same as <see cref="AtTemperature"/>, but it does not give up as early just below the critical point. Searches that try
    /// many temperatures should not use it, because it takes long to find nothing.
    /// </summary>
    /// <inheritdoc cref="AtTemperature"/>
    public StableState AtTemperatureWithEveryEffort(double temperature, Property property, double value) =>
        TryFindAtTemperature(temperature, property, value)
        ?? FindFromBorders(KnownCondition.OfTemperature(temperature), property, value)
        ?? FindHiddenLiquid(temperature, property, value)
        ?? FindSaturated(temperature, property, value)
        ?? throw NotFoundAt(temperature, property, value);

    /// <summary>
    /// Finds a liquid that the usual search misses, because it stops at a uniform state with the same value that is not stable.
    /// </summary>
    private StableState? FindHiddenLiquid(double temperature, Property property, double value) =>
        IsEnergy(property)
        && _uniform.AllAtTemperature(temperature, property, value).FirstOrDefault(IsStable) is { } liquid
            ? new StableState(liquid)
            : null;

    /// <summary>
    /// Finds the boiling liquid or the condensing vapour itself. The last digits decide whether a uniform mixture of this density
    /// counts as stable.
    /// </summary>
    private StableState? FindSaturated(double temperature, Property property, double value) =>
        s_saturatedQualities
            .Select(quality => _quality.TryFind(KnownCondition.OfTemperature(temperature), quality))
            .OfType<PhasePair>()
            .Select(pair => new StableState(pair))
            .FirstOrDefault(state => Math.Abs(state[property] - value) <= Tolerance * (Math.Abs(value) + 1));

    private FluidPropertyException NotFoundAt(double temperature, Property property, double value) =>
        _uniform.NotFound((Property.Temperature, temperature), (property, value));

    private StableState? TryFindAtTemperature(double temperature, Property property, double value)
    {
        UniformPhase[] uniform = property == Property.MassQuality
            ? []
            : [.. _uniform.AtTemperature(temperature, property, value)];
        UniformPhase? single = uniform.FirstOrDefault(IsStable);
        bool isDense = single?.Density > _mixture.DensityBetweenGasAndLiquid;
        bool isBeyondRange = single?.Point.Pressure > _mixture.Limits.MaximumPressure;
        if (single is not null && !(isDense && (HasSeveralPressures(property) || isBeyondRange)))
        {
            bool isOnlyOne = !isDense || property != Property.MolarEntropy || HasLessEntropyThanBoiling(single);
            return (isOnlyOne ? null : SearchUpTo(single.Point.Pressure)) ?? new StableState(single);
        }

        double highestPressure = single?.Point.Pressure ?? _mixture.Limits.MaximumPressure;
        StableState? boiling = FindBoiling(uniform, KnownCondition.OfTemperature(temperature), property, value)
            ?? SearchUpTo(highestPressure);
        if (HasSeveralPressures(property) && boiling?.Pair is { } pair && RisesWithPressure(pair, property))
        {
            boiling = SearchUpTo(pair.Pressure) ?? boiling;
        }

        return boiling is not null && boiling.Point.Pressure <= highestPressure ? boiling
            : single is not null ? new StableState(single)
            : boiling;

        StableState? SearchUpTo(double highest) => StableStateSearch.Find(
            PressuresUpTo(highest), pressure => _quality.Equilibrium.TryFind(temperature, pressure), property, value, Tolerance);
    }

    /// <summary>
    /// Whether a property of a boiling mixture rises when it is compressed at constant temperature. Enthalpy and internal
    /// energy first fall, because vapour condenses, and may rise again later. So there may be a state with a lower pressure
    /// and the same value.
    /// </summary>
    private bool RisesWithPressure(PhasePair pair, Property property)
    {
        const double SmallStep = 1e-3; // as a part of the pressure
        return _split.FindNear(pair, pair.Temperature, pair.Pressure * (1 - SmallStep)) is { } expanded
            && new StableState(expanded)[property] < new StableState(pair)[property];
    }

    /// <summary>
    /// Whether a liquid has less entropy than the boiling liquid at the same temperature, as almost all compressed liquids
    /// have. Then no boiling mixture has the same entropy. If the mixture separates into two liquids, this is not known.
    /// </summary>
    private bool HasLessEntropyThanBoiling(UniformPhase liquid) =>
        _quality.TryFind(KnownCondition.OfTemperature(liquid.Point.Temperature), quality: 0) is { } bubble
        && bubble.Vapour.Density < bubble.Vapour.Mixture.DensityBetweenGasAndLiquid
        && new StableState(liquid)[Property.MolarEntropy] <= new StableState(bubble)[Property.MolarEntropy];

    /// <summary>Whether a property can have the same value at several pressures of one temperature.</summary>
    private static bool HasSeveralPressures(Property property) =>
        property is Property.MolarEnthalpy or Property.MolarInternalEnergy;

    /// <summary>Finds the temperature and the phases.</summary>
    /// <param name="pressure">In Pa.</param>
    /// <param name="property">Molar density, enthalpy, entropy or internal energy, or the mass quality.</param>
    /// <param name="value">Its value.</param>
    /// <exception cref="SolutionNotFoundException">There is no such state.</exception>
    public StableState AtPressure(double pressure, Property property, double value)
    {
        UniformPhase? uniform = property == Property.MassQuality
            ? null
            : _uniform.AtPressure(pressure, property, value);
        StableState? single = uniform is not null && IsStable(uniform) ? new StableState(uniform) : null;
        if (single is not null && _stability.KnowsAllLiquids(uniform!))
        {
            return single;
        }

        StableState? boiling =
            FindBoiling(uniform is null ? [] : [uniform], KnownCondition.OfPressure(pressure), property, value);

        // If a liquid is missing at the temperature of the uniform state, the real state is warmer: condensation gives heat.
        bool isBetter = single is null
            || (boiling?.Pair is { } pair
                && pair.Temperature > uniform!.Point.Temperature && _stability.KnowsAllLiquids(pair.Vapour));
        StableState? state = isBetter ? boiling : single;
        if (state?.Pair is { } unsure && IsEnergy(property) && FallsWithTemperature(unsure, property))
        {
            return SearchAbove(HeatedALittle(unsure.Temperature)) ?? state;
        }

        return state
            ?? (property == Property.MolarDensity ? FindColdWater(pressure, value) : null)
            ?? SearchAbove(_uniform.LowestTemperature)
            ?? throw _uniform.NotFound((Property.Pressure, pressure), (property, value));

        StableState? SearchAbove(double lowest) => StableStateSearch.Find(
            TemperaturesDownTo(lowest), temperature => _quality.Equilibrium.TryFind(temperature, pressure), property, value, Tolerance);
    }

    /// <summary>
    /// Whether a boiling mixture loses energy or entropy when it is heated at constant pressure. That is impossible, but far below
    /// the freezing point the equation of a component can have such a liquid. Then there may be a warmer state with the same value.
    /// </summary>
    private bool FallsWithTemperature(PhasePair pair, Property property) =>
        _split.FindNear(pair, HeatedALittle(pair.Temperature), pair.Pressure) is { } heated
        && new StableState(heated)[property] < new StableState(pair)[property];

    private static double HeatedALittle(double temperature) => temperature * (1 + 1e-3);

    private static bool IsEnergy(Property property) =>
        property is Property.MolarEnthalpy or Property.MolarEntropy or Property.MolarInternalEnergy;


    /// <summary>
    /// Finds a liquid close to the temperature at which water has its highest density, about 277 K. The usual search expects that
    /// the density falls with temperature, and can lose its way there. Two temperatures have the same density then. As for a pure
    /// fluid, the warmer one is returned.
    /// </summary>
    private StableState? FindColdWater(double pressure, double density) =>
        _uniform.AtPressure(pressure, Property.MolarDensity, density, Phase.Liquid) is { } liquid && IsStable(liquid)
            ? new StableState(liquid)
            : null;

    /// <summary>
    /// Finds liquid and vapour for a pressure and an energy, or returns null if the mixture is uniform. In contrast to
    /// <see cref="AtPressure"/>, it gives up early where a state is hard to find.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    public StableState? TryFindBoiling(double pressure, Property property, double value)
    {
        UniformPhase? uniform = _uniform.AtPressure(pressure, property, value);
        return uniform is not null && IsStable(uniform)
            ? null
            : FindBoiling(uniform is null ? [] : [uniform], KnownCondition.OfPressure(pressure), property, value);
    }

    /// <summary>
    /// Finds liquid and vapour close to a known state, but does not test whether they are stable. This is many times faster.
    /// </summary>
    /// <param name="known">The known state.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="property">Molar density or entropy.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The state, or null if the known one is uniform or if there is no solution nearby.</returns>
    public StableState? Follow(StableState known, double temperature, Property property, double value)
    {
        if (known.Pair is not { } pair)
        {
            return null;
        }

        PhasePair? start = _solver.MoveTo(pair, temperature, pair.Pressure, pair.Quality, pair.LogRatios) is { } moved
            ? _solver.Solve(moved, _solver.LogTemperature, _solver.Quality)
            : null;
        start ??= _split.FindNear(pair, temperature, pair.Pressure);
        return start is not null && Vary(start, KnownCondition.OfTemperature(temperature), property, value) is { } found
            ? new StableState(found)
            : null;
    }

    /// <summary>Whether a uniform state that was found from its density is the one that the mixture really takes.</summary>
    public bool IsStable(UniformPhase phase)
    {
        (double temperature, double pressure) = (phase.Point.Temperature, phase.Point.Pressure);
        return pressure > 0
            && new PhaseFactory(equation, temperature, pressure).Confirms(phase)
            && _stability.IsStable(phase);
    }

    /// <summary>
    /// Finds liquid and vapour. The search starts from the phases into which an unstable uniform state splits, from the dew
    /// point or from the bubble point.
    /// </summary>
    /// <param name="unstable">Uniform states with both properties.</param>
    /// <param name="known">The temperature or the pressure.</param>
    /// <param name="property">The other property.</param>
    /// <param name="value">Its value.</param>
    private StableState? FindBoiling(
        UniformPhase[] unstable, KnownCondition known, Property property, double value)
    {
        return Starts()
            .OfType<PhasePair>()
            .Select(start => Vary(start, known, property, value))
            .OfType<PhasePair>()
            .FirstOrDefault(pair => !_stability.FindBetterPhases(pair).Any()) is { } found
                ? new StableState(found)
                : null;

        // Usually the dew point has the lowest pressure, and the first solution on the way from there is the wanted one of
        // several. If there is only one, the other starts are closer.
        IEnumerable<PhasePair?> Starts() => known.IsTemperature && HasSeveralPressures(property)
            ? DewPoint().Concat(BubblePoint()).Concat(Splits())
            : Splits().Concat(DewPoint()).Concat(BubblePoint());

        IEnumerable<PhasePair?> Splits() => unstable
            .Select(phase => phase.Point)
            .Where(point => point.Pressure > 0)
            .Select(point => _quality.Equilibrium.TryFind(point.Temperature, point.Pressure)?.Pair);

        IEnumerable<PhasePair?> DewPoint()
        {
            yield return _quality.TryFind(known, quality: 1);
        }

        IEnumerable<PhasePair?> BubblePoint()
        {
            yield return _quality.TryFind(known, quality: 0);
        }
    }

    /// <summary>Finds liquid and vapour, starting from states that are only found with the greatest effort.</summary>
    private StableState? FindFromBorders(KnownCondition known, Property property, double value) =>
        new[] { 1, 0, 0.5 }
            .Select(quality => _quality.TryFindWithEveryEffort(known, quality))
            .OfType<PhasePair>()
            .Select(start => Vary(start, known, property, value))
            .OfType<PhasePair>()
            .FirstOrDefault(_quality.IsRealState) is { } found
                ? new StableState(found)
                : null;

    /// <summary>
    /// Changes the amounts of both phases until a property is right. The temperature or the pressure stays the same.
    /// </summary>
    /// <param name="start">Two phases in equilibrium.</param>
    /// <param name="known">The temperature or the pressure, which stays the same.</param>
    /// <param name="property">The property.</param>
    /// <param name="value">Its wanted value.</param>
    /// <returns>The pair, or null if this is not possible.</returns>
    private PhasePair? Vary(PhasePair start, KnownCondition known, Property property, double value)
    {
        // If a mixture boils within a narrow range of pressures, only the quality can be varied. If it boils within a very
        // wide one, a small change of the quality can need a pressure that does not exist.
        const double SmallChange = 1e-3;
        PhasePair? next = SolveAt(start, SmallChange);
        bool isNarrow = next is null || Math.Abs(next.Quality - start.Quality) > SmallChange;
        return isNarrow
            ? VaryQuality(start, known, property, value) ?? VaryCondition()
            : VaryCondition() ?? VaryQuality(start, known, property, value);

        PhasePair? VaryCondition() => Vary(start, 0, SolveAt, property, value);

        // The variable is ln(p / p_start), or ln(T / T_start) if the pressure stays the same.
        PhasePair? SolveAt(PhasePair near, double variable)
        {
            (double temperature, double pressure) = known.With(known.OtherOf(start) * Math.Exp(variable));
            return pressure <= LargestExtrapolation * _mixture.Limits.MaximumPressure
                ? _split.FindNear(near, temperature, pressure)
                : null;
        }
    }

    private PhasePair? VaryQuality(PhasePair start, KnownCondition known, Property property, double value)
    {
        return Vary(start, start.Quality, SolveAt, property, value) is { Quality: >= 0 and <= 1 } found ? found : null;

        // On the way, one amount can be a little negative. The equations still hold.
        PhasePair? SolveAt(PhasePair near, double quality)
        {
            const double Overshoot = 0.05;
            return quality is > -Overshoot and < 1 + Overshoot ? _quality.ChangeQuality(near, known, quality) : null;
        }
    }

    /// <summary>Changes a variable until a property is right.</summary>
    private static PhasePair? Vary(
        PhasePair start, double variable, Func<PhasePair, double, PhasePair?> solveAt, Property property, double value)
    {
        const double FirstStep = 0.003;
        const double SmallestStep = 1e-3;
        const double Rounding = 1e-12;
        PhasePair now = start;
        double last = variable;
        double step = variable < 0.5 ? FirstStep : -FirstStep;
        if (solveAt(start, variable + step) is null)
        {
            step = -step; // A dew point or a bubble point is the end of a line, and there are two phases on one side only.
        }

        // If the start has almost the right value already, the variable is almost zero, and only the difference tells the end.
        double scale = Math.Abs(value) + 1;
        RootResult root = RootNearGuess.Secant(DifferenceAt, variable, step, residualTolerance: Rounding * scale);
        return root.Found && Math.Abs(DifferenceAt(root.Root)) <= Tolerance * scale ? now : null;

        double DifferenceAt(double next)
        {
            if (Continuation.Follow(now, last, next, SmallestStep, solveAt) is not { } pair)
            {
                return double.NaN;
            }

            (now, last) = (pair, next);
            return new StableState(pair)[property] - value;
        }
    }

    private static IEnumerable<double> PressuresUpTo(double highest)
    {
        double ratio = Math.Sqrt(10);
        for (double pressure = LowestPressure; pressure < highest; pressure *= ratio)
        {
            yield return pressure;
        }

        yield return highest;
    }

    private IEnumerable<double> TemperaturesDownTo(double lowest)
    {
        const double Ratio = 0.95;
        for (double temperature = _uniform.HighestTemperature; temperature > lowest; temperature *= Ratio)
        {
            yield return temperature;
        }

        yield return lowest;
    }
}
