using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds states with two phases that have a given vapour quality at a known temperature or pressure. There can be several of
/// them. Whether one is stable and useful is decided by <see cref="QualityFlash"/>.
/// </summary>
/// <param name="equation">The equation of the components.</param>
/// <param name="whole">The composition of the whole mixture.</param>
/// <param name="solver">Solves the equations of equilibrium.</param>
internal sealed class QualityCandidates(IMixtureEquation equation, Composition whole, EquilibriumSolver solver)
{
    /// <summary>The results of <see cref="ChangeQualityOnce"/>. Searches ask for the same quality several times.</summary>
    private readonly Dictionary<(PhasePair Start, KnownCondition Known, double Quality), PhasePair?> _changed = [];

    /// <summary>The states at known temperature and pressure. It remembers those that were found.</summary>
    public PhaseEquilibrium Equilibrium { get; } = new(equation, whole);

    /// <summary>In K. The search looks for two phases down to here. It can still end at a lower temperature.</summary>
    public double LowestTemperature { get; } = 0.5 * equation.At(whole).Limits.MinimumTemperature;

    private double HighestCriticalTemperature => equation.Components.Max(component => component.CriticalTemperature);

    /// <summary>Returns solutions of the equations of equilibrium, first the usual one and then those that take longer.</summary>
    public IEnumerable<PhasePair> All(KnownCondition known, double quality)
    {
        PhasePair? usual = FromEstimate(known, quality);
        return new[] { usual }.Concat(FromInside(known, quality)).OfType<PhasePair>();
    }

    /// <summary>
    /// Close to a critical point, the search for a bubble point can end at the dew point, and the other way round. Then the
    /// lighter phase stands in the place of the liquid. But this is an exact state with two phases, and the way to the wanted
    /// one is short.
    /// </summary>
    /// <returns>The wanted state, or null if the search did not end there.</returns>
    public PhasePair? FromOtherBorder(KnownCondition known, double quality) =>
        FromEstimate(known, quality) is { } found && found.Liquid.MassDensity < found.Vapour.MassDensity
            ? ChangeQuality(found.WithDenserLiquid(), known, quality)
            : null;

    /// <summary>
    /// Starts from states with two phases at the known temperature or pressure, and changes their quality step by step. This
    /// succeeds also where the estimate is of no use. There can be several regions of two phases, with three phases between them.
    /// </summary>
    public IEnumerable<PhasePair?> FromInside(KnownCondition known, double quality)
    {
        (double Temperature, double Pressure) change = FindChangeOfUniformState(known);
        if (whole.Count == 1)
        {
            // At a given temperature and pressure, a single component never has two phases, except exactly where it boils. But this
            // is the condition that was just found. Both phases have the same composition, so ln K is 0.
            yield return solver.CreateStart(change.Temperature, change.Pressure, quality, [0]) is { } boiling
                ? Improve(boiling, known)
                : null;
            yield break;
        }

        if (Equilibrium.TryFind(change.Temperature, change.Pressure)?.Pair is { } first)
        {
            yield return ChangeQualityOnce(first, known, quality);
        }

        foreach ((double temperature, double pressure) in ConditionsToTry(known))
        {
            if (Equilibrium.TryFind(temperature, pressure)?.Pair is { } inside)
            {
                yield return ChangeQualityOnce(inside, known, quality);
            }
        }
    }

    /// <summary>The same as <see cref="ChangeQuality"/>, but it remembers the result.</summary>
    private PhasePair? ChangeQualityOnce(PhasePair start, KnownCondition known, double quality)
    {
        if (!_changed.TryGetValue((start, known, quality), out PhasePair? found))
        {
            found = ChangeQuality(start, known, quality);
            _changed.Add((start, known, quality), found);
        }

        return found;
    }

    /// <summary>Changes the quality of a known state while its temperature or pressure stays the same.</summary>
    /// <param name="start">The known state.</param>
    /// <param name="known">The temperature or the pressure that stays the same.</param>
    /// <param name="quality">The wanted quality.</param>
    /// <returns>The state, or null if there is none.</returns>
    public PhasePair? ChangeQuality(PhasePair start, KnownCondition known, double quality)
    {
        const double SmallestStep = 1e-3;
        return Continuation.Follow(start, start.Quality, quality, SmallestStep, SolveAt);

        PhasePair? SolveAt(PhasePair near, double next) =>
            solver.MoveTo(near, near.Temperature, near.Pressure, next, near.LogRatios) is { } moved
            && solver.Solve(moved, solver.NumberOf(known), solver.Quality) is { } found
            && !found.IsExchanged(near)
                ? found
                : null;
    }

    /// <summary>
    /// Changes the temperature or the pressure of a known state, whichever is given, while its quality stays the same. The
    /// steps become shorter as the critical point comes closer.
    /// </summary>
    /// <param name="start">A state with the wanted quality.</param>
    /// <param name="known">The wanted temperature or pressure.</param>
    /// <returns>The state, or null if there is none.</returns>
    public PhasePair? ChangeCondition(PhasePair start, KnownCondition known)
    {
        const double SmallestStep = 1e-6; // of ln T or ln p
        double from = Math.Log(known.IsTemperature ? start.Temperature : start.Pressure);
        double to = Math.Log(known.Value);
        return Continuation.Follow(start, from, to, SmallestStep, SolveAt);

        PhasePair? SolveAt(PhasePair near, double logarithm)
        {
            KnownCondition next = known with { Value = logarithm == to ? known.Value : Math.Exp(logarithm) };
            (double temperature, double pressure) = next.With(next.OtherOf(near));
            return solver.MoveTo(near, temperature, pressure, near.Quality, near.LogRatios) is { } moved
                && solver.Solve(moved, solver.NumberOf(next), solver.Quality) is { } found
                && !found.IsExchanged(near)
                    ? found
                    : null;
        }
    }

    /// <summary>Solves the equations of equilibrium for a known quality, beginning with an estimate.</summary>
    public PhasePair? Improve(PhasePair estimate, KnownCondition known) =>
        solver.Solve(Substitute(estimate, known), solver.NumberOf(known), solver.Quality);

    // ---- An estimate, and its improvement. ----

    /// <summary>The usual solution. It is found fast, except in extreme cold and next to critical points.</summary>
    public PhasePair? FromEstimate(KnownCondition known, double quality) =>
        Estimate(known, quality) is { } estimate ? Improve(estimate, known) : null;

    /// <summary>
    /// Finds the temperature or the pressure at which the ratios of <see cref="WilsonEstimate"/> give this quality.
    /// </summary>
    private PhasePair? Estimate(KnownCondition known, double quality)
    {
        (double lowest, double highest) = known.IsTemperature
            ? (Math.Log(1e-6), Math.Log(1e10)) // Pa
            : (Math.Log(5), Math.Log(1e4)); // K
        RootResult root = BracketedRoot.Brent(
            logOther => Imbalance(LogRatiosAt(logOther), quality), lowest, highest, absoluteTolerance: 1e-6);
        if (!root.Found)
        {
            return null;
        }

        (double temperature, double pressure) = known.With(Math.Exp(root.Root));
        return solver.CreateStart(temperature, pressure, quality, LogRatiosAt(root.Root));

        double[] LogRatiosAt(double logOther)
        {
            (double temperature, double pressure) = known.With(Math.Exp(logOther));
            return WilsonEstimate.LogRatios(equation, temperature, pressure);
        }
    }

    /// <summary>
    /// Whether the ratios are too large or too small for this quality. The logarithm of both sums does not overflow at
    /// conditions that are far away, and has the same sign as their difference.
    /// </summary>
    private double Imbalance(double[] logRatios, double quality)
    {
        const double Extreme = 500;
        double[] bounded = [.. logRatios.Select(logRatio => Math.Clamp(logRatio, -Extreme, Extreme))];
        return Math.Log(
            MaterialBalance.VapourAmounts(whole, bounded, quality).Sum()
            / MaterialBalance.LiquidAmounts(whole, bounded, quality).Sum());
    }

    /// <summary>
    /// Improves an estimate until Newton's method for all unknowns can start: calculates the ratios from the fugacities, and
    /// then the temperature or pressure at which both compositions would add up to 1.
    /// </summary>
    private PhasePair Substitute(PhasePair start, KnownCondition known)
    {
        const int MaximumSteps = 20;
        const double GoodStart = 1e-3;
        PhasePair now = start;
        for (int i = 0; i < MaximumSteps && now.FugacityError > GoodStart; i++)
        {
            double[] logRatios = now.LogRatiosFromFugacities;
            double step = StepOfTheOther(now, logRatios, known);
            (double temperature, double pressure) = known.With(known.OtherOf(now) * Math.Exp(step));
            var phases = new PhaseFactory(equation, temperature, pressure);
            double[] liquidAmounts = MaterialBalance.LiquidAmounts(whole, logRatios, now.Quality);
            double[] vapourAmounts = MaterialBalance.VapourAmounts(whole, logRatios, now.Quality);
            if (phases.FollowOrCreate(now.Liquid, liquidAmounts) is not { } liquid
                || phases.FollowOrCreate(now.Vapour, vapourAmounts) is not { } vapour)
            {
                break;
            }

            now = new PhasePair(logRatios, now.Quality, liquid, vapour);
        }

        return now;
    }

    /// <summary>A Newton step for ln T or ln p, whichever is not known.</summary>
    private double StepOfTheOther(PhasePair pair, double[] logRatios, KnownCondition known)
    {
        const double LongestStepOfTemperature = 0.05;
        const double LongestStepOfPressure = 0.5;
        double[] x = MaterialBalance.LiquidAmounts(whole, logRatios, pair.Quality);
        double[] y = MaterialBalance.VapourAmounts(whole, logRatios, pair.Quality);
        PartialProperties liquid = pair.Liquid.Properties.Value;
        PartialProperties vapour = pair.Vapour.Properties.Value;
        double slope = whole.Average(i => x[i] / whole[i] * y[i] / whole[i] * SlopeOfLogRatio(i));
        double step = -(y.Sum() - x.Sum()) / slope;
        double longest = known.IsTemperature ? LongestStepOfPressure : LongestStepOfTemperature;
        return double.IsFinite(step) ? Math.Clamp(step, -longest, longest) : 0;

        double SlopeOfLogRatio(int i) => known.IsTemperature
            ? pair.Pressure * (liquid.LogFugacityPerPressure(i) - vapour.LogFugacityPerPressure(i))
            : pair.Temperature * (liquid.LogCoefficientPerTemperature(i) - vapour.LogCoefficientPerTemperature(i));
    }

    // ---- Conditions at which the mixture has two phases. ----

    /// <summary>
    /// Finds the condition at which the mixture would change from gas to liquid if it stayed uniform. Both have the same Gibbs
    /// energy there, so it certainly forms two phases instead, unless this is above its critical region.
    /// </summary>
    private (double Temperature, double Pressure) FindChangeOfUniformState(KnownCondition known)
    {
        const int Halvings = 30;
        const double LowestPressure = 1e-3;
        IMixtureAtComposition mixture = equation.At(whole);
        Isotherm? isotherm = known.IsTemperature ? new Isotherm(mixture, known.Value) : null;
        (double gas, double liquid) = known.IsTemperature
            ? (LowestPressure, mixture.Limits.MaximumPressure)
            : (HighestCriticalTemperature, LowestTemperature);
        for (int i = 0; i < Halvings; i++)
        {
            double middle = Math.Sqrt(gas * liquid);
            (gas, liquid) = IsGas(middle) ? (middle, liquid) : (gas, middle);
        }

        return known.With(gas);

        // Where the pressure is so high, or the temperature so low, that the equation has no density, the mixture is no gas.
        bool IsGas(double other)
        {
            (double temperature, double pressure) = known.With(other);
            double? density = (isotherm ?? new Isotherm(mixture, temperature)).FindStableDensity(pressure);
            return density < mixture.DensityBetweenGasAndLiquid;
        }
    }

    /// <summary>
    /// Temperatures and pressures that cover the range in which mixtures boil. They start on the side of the vapour, because
    /// two liquids can form on the other one.
    /// </summary>
    private IEnumerable<(double Temperature, double Pressure)> ConditionsToTry(KnownCondition known)
    {
        const int Count = 16;
        MixtureLimits limits = equation.At(whole).Limits;
        (double first, double last) = known.IsTemperature
            ? (Math.Max(limits.MinimumPressure, 100), limits.MaximumPressure)
            : (HighestCriticalTemperature, limits.MinimumTemperature);
        for (int i = 0; i < Count; i++)
        {
            double other = first * Math.Pow(last / first, (double)i / (Count - 1));
            yield return known.With(other);
        }
    }
}
