using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>Distributes an unstable mixture among two phases of the same temperature and pressure.</summary>
/// <remarks>
/// M. L. Michelsen, The isothermal flash problem, part II: Phase-split calculation, Fluid Phase Equilib. 9 (1982) 21. The
/// equilibrium is the distribution with the lowest Gibbs energy.
/// </remarks>
/// <param name="equation">The equation of the components.</param>
/// <param name="whole">The composition of the whole mixture.</param>
internal sealed class PhaseSplit(IMixtureEquation equation, Composition whole)
{
    /// <summary>
    /// A phase with a smaller share is not there. Whether there is a trace of it depends on the last digits of temperature
    /// and pressure.
    /// </summary>
    private const double SmallestShare = 1e-10;

    /// <summary>
    /// Rounding error of a Gibbs energy divided by R·T. With a share below about 2e-6, a second phase gains less than this. It is a
    /// real one all the same, because a split is only searched for a mixture that is not stable as a single phase.
    /// </summary>
    private const double RoundingOfGibbsEnergy = 1e-12;

    private readonly EquilibriumSolver _solver = new(equation, whole);

    /// <summary>Finds the equilibrium of two phases.</summary>
    /// <param name="uniform">The mixture as a single phase, or null if that does not exist.</param>
    /// <param name="first">A phase that takes part in the split, or a guess of it.</param>
    /// <param name="second">The other one.</param>
    /// <returns>
    /// Two phases whose Gibbs energy is not higher than that of the uniform mixture, or null if no such equilibrium was found.
    /// </returns>
    public PhasePair? Find(UniformPhase? uniform, UniformPhase first, UniformPhase second)
    {
        PhasePair? result = StartFrom(first, second) is { } guess ? SolveFrom(Substitute(guess)) : null;
        bool isFound = IsImprovement(result, uniform);
        if (!isFound && uniform is not null)
        {
            result = StartWithLittleOf(second, uniform) is { } start && Minimise(start) is { } lowest
                ? SolveFrom(lowest)
                : null;
            isFound = IsImprovement(result, uniform);
        }

        return isFound ? result!.WithDenserLiquid() : null;
    }

    /// <summary>
    /// The equilibrium at another temperature and pressure that is close to a known one, or null if there is none.
    /// </summary>
    public PhasePair? FindNear(PhasePair known, double temperature, double pressure) =>
        _solver.MoveTo(known, temperature, pressure, known.Quality, known.LogRatios) is { } start
        && SolveFrom(start) is { } result && IsRealSplit(result)
            ? result
            : null;

    private PhasePair? SolveFrom(PhasePair start) =>
        _solver.Solve(start, _solver.LogTemperature, _solver.LogPressure);

    private bool IsImprovement(PhasePair? pair, UniformPhase? uniform)
    {
        return pair is not null
            && IsRealSplit(pair)
            && !pair.IsTrivial
            && (uniform is null || pair.ReducedGibbsEnergy < uniform.ReducedGibbsEnergy + RoundingOfGibbsEnergy)
            && new PhaseFactory(equation, pair.Temperature, pair.Pressure) is var phases
            && phases.Confirms(pair.Liquid)
            && phases.Confirms(pair.Vapour);
    }

    /// <summary>Whether there is more than a trace of both phases.</summary>
    public static bool IsRealSplit(PhasePair pair) => pair.Quality is > SmallestShare and < 1 - SmallestShare;

    /// <summary>Two phases with the ratios that follow from the fugacities in them.</summary>
    private PhasePair? StartFrom(UniformPhase first, UniformPhase second)
    {
        (UniformPhase liquid, UniformPhase vapour) =
            first.MassDensity > second.MassDensity ? (first, second) : (second, first);
        double[] logRatios = [.. liquid.Composition.Zip(vapour.Composition, (x, y) => Math.Log(y / x))];
        return Improve(new PhasePair(logRatios, 0, liquid, vapour));
    }

    /// <summary>
    /// Replaces the ratios by those that follow from the fugacities, again and again. This always goes in the direction of the
    /// equilibrium, but slower and slower. So the last steps are extrapolated.
    /// </summary>
    private PhasePair Substitute(PhasePair start)
    {
        const int Rounds = 4;
        const int StepsPerRound = 3;
        const double GoodStart = 1e-3;
        const double SlowestRatio = 0.95;
        PhasePair now = start;
        for (int round = 0; round < Rounds; round++)
        {
            double[] change = [];
            (double size, double ratio) = (0, 0);
            for (int i = 0; i < StepsPerRound; i++)
            {
                change = [.. now.LogRatiosFromFugacities.Zip(now.LogRatios, (after, before) => after - before)];
                if (change.Max(Math.Abs) < GoodStart)
                {
                    return now;
                }

                double sizeBefore = size;
                size = Math.Sqrt(change.Sum(part => part * part));
                ratio = sizeBefore > 0 ? size / sizeBefore : 0;
                if (Improve(now) is not { } next)
                {
                    return now;
                }

                now = next;
            }

            if (ratio is > 0 and < SlowestRatio)
            {
                PhasePair? further = WithRatios(
                    now, [.. now.LogRatios.Zip(change, (logRatio, part) => logRatio + part * ratio / (1 - ratio))]);
                now = further?.ReducedGibbsEnergy < now.ReducedGibbsEnergy ? further : now;
            }
        }

        return now;
    }

    /// <summary>
    /// Replaces the ratios by those that follow from the fugacities. If one of the phases would not exist then, goes only a part
    /// of this way.
    /// </summary>
    private PhasePair? Improve(PhasePair pair)
    {
        double[] parts = [1, 0.5, 0.25, 0.1];
        double[] wanted = pair.LogRatiosFromFugacities;
        return parts
            .Select(part => WithRatios(
                pair, [.. pair.LogRatios.Zip(wanted, (before, after) => before + part * (after - before))]))
            .FirstOrDefault(next => next is not null);
    }

    /// <summary>
    /// Gives both phases the compositions that follow from the ratios and from the material balance. Returns null if the
    /// ratios are impossible or if one of the phases has no density.
    /// </summary>
    private PhasePair? WithRatios(PhasePair pair, double[] logRatios)
    {
        // No component prefers one phase so much. Such a number comes from a density at which the equation has no meaning.
        const double LargestLogRatio = 1000;
        if (!logRatios.All(logRatio => Math.Abs(logRatio) < LargestLogRatio))
        {
            return null;
        }

        var phases = new PhaseFactory(equation, pair.Temperature, pair.Pressure);
        double quality = MaterialBalance.QualityOf(whole, logRatios);
        double[] liquidAmounts = MaterialBalance.LiquidAmounts(whole, logRatios, quality);
        double[] vapourAmounts = MaterialBalance.VapourAmounts(whole, logRatios, quality);
        return phases.FollowOrCreate(pair.Liquid, liquidAmounts) is { } liquid
            && phases.FollowOrCreate(pair.Vapour, vapourAmounts) is { } vapour
                ? new PhasePair(logRatios, quality, liquid, vapour)
                : null;
    }

    /// <summary>
    /// Forms so little of a new phase that the rest hardly changes. If the uniform mixture is not stable against this phase,
    /// that lowers the Gibbs energy in any case.
    /// </summary>
    /// <returns>The new phase and the rest, or null if the Gibbs energy does not fall.</returns>
    private PhasePair? StartWithLittleOf(UniformPhase newPhase, UniformPhase uniform)
    {
        const double LargestPart = 0.5; // of the component that is used up first
        const double SmallestPart = 1e-5;
        var phases = new PhaseFactory(equation, uniform.Point.Temperature, uniform.Point.Pressure);
        double available = whole.Zip(newPhase.Composition, (z, w) => z / w).Min();
        for (double part = LargestPart; part > SmallestPart; part /= 4)
        {
            double share = part * available;
            double[] rest = [.. whole.Zip(newPhase.Composition, (z, w) => z - share * w)];
            if (phases.Follow(uniform, rest) is { } remaining)
            {
                double[] logRatios =
                    [.. newPhase.Composition.Zip(remaining.Composition, (w, other) => Math.Log(w / other))];
                var pair = new PhasePair(logRatios, share, remaining, newPhase);
                if (pair.ReducedGibbsEnergy < uniform.ReducedGibbsEnergy)
                {
                    return pair;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Goes downhill on the surface of the Gibbs energy. It is slower than the other methods, but cannot be misled.
    /// </summary>
    /// <returns>The lowest point that was found, or null if one of the phases vanishes.</returns>
    private PhasePair? Minimise(PhasePair start)
    {
        const double Radius = 0.5;
        var phases = new PhaseFactory(equation, start.Temperature, start.Pressure);

        double[] vapourAmounts = [.. start.Vapour.Composition.Select(y => start.Quality * y)];
        if (Evaluate(start, vapourAmounts) is not { } first)
        {
            return null;
        }

        PhasePair result = TrustRegion.Minimise(
            first, (last, amounts) => Evaluate(last.Pair, amounts), point => point.IsFinished, Radius).Pair;
        return result.IsTrivial ? null : result;

        SplitPoint? Evaluate(PhasePair last, double[] amounts)
        {
            double[] liquidAmounts = [.. amounts.Select((amount, i) => whole[i] - amount)];
            return liquidAmounts.Min() > 0
                && phases.Follow(last.Liquid, liquidAmounts) is { } liquid
                && phases.Follow(last.Vapour, amounts) is { } vapour
                    ? new SplitPoint(whole, amounts, liquid, vapour)
                    : null;
        }
    }

    /// <summary>A distribution of the components as a point on the surface of the Gibbs energy.</summary>
    private sealed class SplitPoint : ISmoothPoint
    {
        public SplitPoint(Composition whole, double[] vapourAmounts, UniformPhase liquid, UniformPhase vapour)
        {
            Position = vapourAmounts;
            Pair = new PhasePair(
                [.. liquid.Composition.Zip(vapour.Composition, (x, y) => Math.Log(y / x))],
                vapourAmounts.Sum(),
                liquid,
                vapour);
            Gradient = [.. vapour.LogReducedFugacities.Zip(
                liquid.LogReducedFugacities, (ofVapour, ofLiquid) => ofVapour - ofLiquid)];
            Scale = [.. vapourAmounts.Select((amount, i) => Math.Sqrt(amount * (whole[i] - amount) / whole[i]))];
        }

        public PhasePair Pair { get; }

        /// <summary>The amounts in the vapour. The rest is liquid.</summary>
        public double[] Position { get; }

        public double Value => Pair.ReducedGibbsEnergy;

        public double[] Gradient { get; }

        public double[] Scale { get; }

        public bool IsFinished
        {
            get
            {
                const double GoodStart = 1e-6;
                return Gradient.Zip(Scale, (slope, scale) => Math.Abs(slope * scale)).Max() < GoodStart;
            }
        }

        /// <summary>
        /// For one mole of a phase, d ln f_i / dn_j = d ln phi_i / dn_j + 1/x_i (only for i = j) - 1.
        /// </summary>
        public double[,] Hessian
        {
            get
            {
                double[,] ofLiquid = Pair.Liquid.LogCoefficientPerAmount;
                double[,] ofVapour = Pair.Vapour.LogCoefficientPerAmount;
                int count = Position.Length;
                var hessian = new double[count, count];
                for (int i = 0; i < count; i++)
                {
                    for (int j = 0; j < count; j++)
                    {
                        double idealLiquid = (i == j ? 1 / Pair.Liquid.Composition[i] : 0) - 1;
                        double idealVapour = (i == j ? 1 / Pair.Vapour.Composition[i] : 0) - 1;
                        hessian[i, j] = (ofLiquid[i, j] + idealLiquid) / (1 - Pair.Quality)
                            + (ofVapour[i, j] + idealVapour) / Pair.Quality;
                    }
                }

                return hessian;
            }
        }
    }
}
