using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds two phases in equilibrium when two of the variables are known, for example temperature and pressure, or pressure and
/// vapour quality.
/// </summary>
/// <remarks>
/// <para>
/// All these tasks have the same unknowns: ln K_i of the N components, ln T, ln p and the vapour quality Q. The same N + 1
/// equations always hold: each component has the same fugacity in both phases, and the fractions of both add up to the same
/// sum. Two unknowns have to be given, and Newton's method finds the others.
/// </para>
/// <para>
/// This form is that of M. L. Michelsen and J. M. Mollerup, Thermodynamic Models (2007), chapter 12. The compositions are
/// calculated from K_i and Q, so the material balance is always satisfied, and fractions of 1e-20 are as exact as large ones.
/// </para>
/// </remarks>
/// <param name="equation">The equation of the components.</param>
/// <param name="whole">The composition of both phases together.</param>
internal sealed class EquilibriumSolver(IMixtureEquation equation, Composition whole)
{
    /// <summary>The largest difference of ln f_i between both phases of a result.</summary>
    public const double FugacityTolerance = 1e-9;

    private readonly int _count = whole.Count;

    /// <summary>The number of ln T. The unknowns before it are ln K_i.</summary>
    public int LogTemperature => _count;

    /// <summary>The number of ln p.</summary>
    public int LogPressure => _count + 1;

    /// <summary>The number of the vapour quality.</summary>
    public int Quality => _count + 2;

    /// <summary>The number of ln T or ln p, whichever is given.</summary>
    public int NumberOf(KnownCondition known) => known.IsTemperature ? LogTemperature : LogPressure;

    /// <summary>Creates two phases that are not in equilibrium yet, from a first guess.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    /// <param name="logRatios">ln K_i.</param>
    /// <returns>The phases, or null if one of them has no density.</returns>
    public PhasePair? CreateStart(double temperature, double pressure, double quality, double[] logRatios)
    {
        var phases = new PhaseFactory(equation, temperature, pressure);
        return phases.Create(MaterialBalance.LiquidAmounts(whole, logRatios, quality), Side.Liquid) is { } liquid
            && phases.Create(MaterialBalance.VapourAmounts(whole, logRatios, quality), Side.Gas) is { } vapour
                ? new PhasePair(logRatios, quality, liquid, vapour)
                : null;
    }

    /// <summary>Returns two phases close to known ones, or null if one of them does not exist there.</summary>
    /// <param name="known">The known phases. Their densities are the start for the new ones.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    /// <param name="logRatios">ln K_i.</param>
    public PhasePair? MoveTo(
        PhasePair known, double temperature, double pressure, double quality, double[] logRatios)
    {
        var phases = new PhaseFactory(equation, temperature, pressure);
        double[] x = MaterialBalance.LiquidAmounts(whole, logRatios, quality);
        double[] y = MaterialBalance.VapourAmounts(whole, logRatios, quality);
        return phases.Follow(known.Liquid, x, CompositionOrder.Second) is { } liquid
            && phases.Follow(known.Vapour, y, CompositionOrder.Second) is { } vapour
                ? new PhasePair(logRatios, quality, liquid, vapour)
                : null;
    }

    /// <summary>Follows the slope of the equations from a first guess to the equilibrium.</summary>
    /// <param name="start">
    /// The first guess. The two known variables have their right values in it already, and they are not changed.
    /// </param>
    /// <param name="firstKnown">The number of one known variable, for example <see cref="LogTemperature"/>.</param>
    /// <param name="secondKnown">The number of the other one.</param>
    /// <returns>
    /// Two different phases whose fugacities agree within <see cref="FugacityTolerance"/>, or null if the search does not
    /// get there. The vapour quality can be outside of 0 to 1.
    /// </returns>
    public PhasePair? Solve(PhasePair start, int firstKnown, int secondKnown)
    {
        const double NoFurtherProgress = 0.5;
        const double Perfect = 1e-13;
        PhasePair now = start;
        double error = ErrorOf(now);
        for (int i = 0; i < EquilibriumSteps.MostSteps; i++)
        {
            if (!double.IsFinite(error) || StepFrom(now, firstKnown, secondKnown) is not { } step
                || Move(now, step) is not { } next)
            {
                return null;
            }

            double nextError = ErrorOf(next);
            bool isEnd = error <= FugacityTolerance && nextError > NoFurtherProgress * error;
            if (isEnd || nextError <= Perfect)
            {
                PhasePair result = nextError < error ? next : now;
                return result.IsTrivial ? null : result;
            }

            (now, error) = (next, nextError);
        }

        return null;
    }

    /// <summary>
    /// d ln p / d ln T of two phases in equilibrium while their quality stays the same, or null if the equations do not determine it.
    /// </summary>
    public double? SlopeOfPressure(PhasePair pair)
    {
        (_, double[,] slopes) = Linearise(pair);
        double[] perTemperature = [.. Enumerable.Range(0, _count + 1).Select(row => -slopes[row, LogTemperature])];
        return SolveFor(slopes, perTemperature, LogTemperature, Quality)?[LogPressure];
    }

    /// <summary>The largest violation of an equation.</summary>
    private double ErrorOf(PhasePair pair) => Math.Max(pair.FugacityError, Math.Abs(ImbalanceOf(pair)));

    /// <summary>Sum of y_i minus sum of x_i.</summary>
    private double ImbalanceOf(PhasePair pair) =>
        MaterialBalance.VapourAmounts(whole, pair.LogRatios, pair.Quality).Sum()
        - MaterialBalance.LiquidAmounts(whole, pair.LogRatios, pair.Quality).Sum();

    /// <summary>Newton's step, or null if the equations do not determine one.</summary>
    private double[]? StepFrom(PhasePair pair, int firstKnown, int secondKnown)
    {
        (double[] errors, double[,] slopes) = Linearise(pair);
        return SolveFor(slopes, [.. errors.Select(error => -error)], firstKnown, secondKnown);
    }

    /// <summary>
    /// Solves the linear equations for all unknowns but two, whose change is zero. Returns null if they are singular.
    /// </summary>
    private double[]? SolveFor(double[,] slopes, double[] rightSide, int firstKnown, int secondKnown)
    {
        int[] unknown =
            [.. Enumerable.Range(0, _count + 3).Where(number => number != firstKnown && number != secondKnown)];
        var matrix = new double[unknown.Length, unknown.Length];
        for (int row = 0; row < unknown.Length; row++)
        {
            for (int column = 0; column < unknown.Length; column++)
            {
                matrix[row, column] = slopes[row, unknown[column]];
            }
        }

        if (LinearSystem.TrySolve(matrix, rightSide) is not { } solution)
        {
            return null;
        }

        var all = new double[_count + 3];
        for (int i = 0; i < unknown.Length; i++)
        {
            all[unknown[i]] = solution[i];
        }

        return all;
    }

    /// <summary>
    /// Returns the errors of the N + 1 equations and their derivatives with respect to all N + 3 unknowns.
    /// </summary>
    public (double[] Errors, double[,] Slopes) Linearise(PhasePair pair)
    {
        double q = pair.Quality;
        double[] x = MaterialBalance.LiquidAmounts(whole, pair.LogRatios, q);
        double[] y = MaterialBalance.VapourAmounts(whole, pair.LogRatios, q);
        double[,] liquid = pair.Liquid.LogCoefficientPerAmount;
        double[,] vapour = pair.Vapour.LogCoefficientPerAmount;
        PartialProperties ofLiquid = pair.Liquid.Properties.Value;
        PartialProperties ofVapour = pair.Vapour.Properties.Value;
        (double sumX, double sumY) = (x.Sum(), y.Sum());

        var slopes = new double[_count + 1, _count + 3];
        for (int j = 0; j < _count; j++)
        {
            // With D = 1 - Q + Q·K: x = z/D and y = K·z/D. The balance x·(1 - Q) + y·Q = z shows that one of both changes in
            // the opposite direction of the other.
            double xPerLogRatio = -x[j] * y[j] / whole[j] * q;
            double yPerLogRatio = x[j] * y[j] / whole[j] * (1 - q);
            double xPerQuality = x[j] * (x[j] - y[j]) / whole[j];
            double yPerQuality = y[j] * (x[j] - y[j]) / whole[j];
            for (int i = 0; i < _count; i++)
            {
                slopes[i, j] = (i == j ? 1 : 0)
                    + vapour[i, j] * yPerLogRatio / sumY - liquid[i, j] * xPerLogRatio / sumX;
                slopes[i, Quality] += vapour[i, j] * yPerQuality / sumY - liquid[i, j] * xPerQuality / sumX;
            }

            slopes[j, LogTemperature] = pair.Temperature
                * (ofVapour.LogCoefficientPerTemperature(j) - ofLiquid.LogCoefficientPerTemperature(j));

            // The coefficients contain 1/p, which is the same in both phases. But the equation gives the pressure of a cold liquid as
            // a tiny difference between large terms, so it would not cancel. The fugacities do not contain it.
            slopes[j, LogPressure] = pair.Pressure
                * (ofVapour.LogFugacityPerPressure(j) - ofLiquid.LogFugacityPerPressure(j));
            slopes[_count, j] = yPerLogRatio - xPerLogRatio;
            slopes[_count, Quality] += yPerQuality - xPerQuality;
        }

        double[] errors =
        [
            .. pair.LogRatios.Zip(pair.LogRatiosFromFugacities, (now, wanted) => now - wanted),
            sumY - sumX,
        ];
        return (errors, slopes);
    }

    /// <summary>
    /// Goes in the direction of a step. A step is shortened if it is too long to be trusted, or if one of the phases does not
    /// exist at its end.
    /// </summary>
    public PhasePair? Move(PhasePair from, double[] step)
    {
        const int Attempts = 12;

        double length = Math.Max(
            step.Take(_count).Max(Math.Abs) / EquilibriumSteps.LongestOfLogRatio,
            Math.Max(
                Math.Abs(step[LogTemperature]) / EquilibriumSteps.LongestOfLogTemperature,
                Math.Max(
                    Math.Abs(step[LogPressure]) / EquilibriumSteps.LongestOfLogPressure,
                    Math.Abs(step[Quality]) / EquilibriumSteps.LongestOfQuality)));
        double share = Math.Min(1, 1 / length);
        for (int i = 0; i < Attempts; i++, share /= 2)
        {
            if (Move(from, step, share) is { } next)
            {
                return next;
            }
        }

        return null;
    }

    /// <summary>Goes a share of a step, or returns null if one of the phases does not exist at its end.</summary>
    private PhasePair? Move(PhasePair from, double[] step, double share)
    {
        double[] logRatios = [.. from.LogRatios.Select((logRatio, i) => logRatio + share * step[i])];
        double quality = from.Quality + share * step[Quality];

        // Outside of 0 to 1, a quality still has a meaning as long as no fraction becomes negative.
        return logRatios.All(logRatio => 1 - quality + quality * Math.Exp(logRatio) > 0)
            ? MoveTo(
                from,
                from.Temperature * Math.Exp(share * step[LogTemperature]),
                from.Pressure * Math.Exp(share * step[LogPressure]),
                quality,
                logRatios)
            : null;
    }
}
