using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds temperature, pressure and both phases of a boiling mixture together, from any two of its properties.
/// </summary>
/// <remarks>
/// <see cref="EquilibriumSolver"/> has N + 1 equations for N + 3 unknowns, and holds two of these. Here the two properties are
/// further equations, so Newton's method finds everything at once instead of a new equilibrium for every guess. It needs a start that
/// is not too far away, and whether the phases are stable is another question.
/// </remarks>
/// <param name="whole">The composition of both phases together.</param>
/// <param name="solver">Gives the equations of the equilibrium.</param>
internal sealed class JointSplit(Composition whole, EquilibriumSolver solver)
{
    private readonly int _count = whole.Count;

    /// <summary>Follows the slopes of all equations to a state with both properties.</summary>
    /// <param name="start">
    /// Two phases close to the wanted ones. If the temperature or the pressure is given, it has this value already.
    /// </param>
    /// <param name="first">Temperature, pressure, or a molar density or energy.</param>
    /// <param name="second">Another one of them.</param>
    /// <returns>
    /// Two different phases in equilibrium, or null if the search does not get there. The vapour quality can be outside of 0 to 1.
    /// </returns>
    public PhasePair? Solve(PhasePair start, KnownProperty first, KnownProperty second)
    {
        const int MaximumSteps = 16; // Usually it takes four to eight. A search that takes longer mostly goes round in circles.
        const double NoFurtherProgress = 0.5;
        const double Perfect = 1e-13;
        PhasePair now = start;
        (double[] errors, double[,] slopes) = Linearise(now, first, second);
        for (int i = 0; i < MaximumSteps; i++)
        {
            double error = errors.Max(Math.Abs);
            if (!double.IsFinite(error) || StepFrom(errors, slopes, first, second) is not { } step
                || solver.Move(now, step) is not { } next)
            {
                return null;
            }

            (errors, slopes) = Linearise(next, first, second);
            double nextError = errors.Max(Math.Abs);
            bool isEnd = error <= EquilibriumSolver.FugacityTolerance && nextError > NoFurtherProgress * error;
            if (isEnd || nextError <= Perfect)
            {
                PhasePair result = nextError < error ? next : now;
                return result.IsTrivial ? null : result;
            }

            now = next;
        }

        return null;
    }

    /// <summary>Newton's step, or null if the equations do not determine one.</summary>
    private double[]? StepFrom(double[] errors, double[,] slopes, KnownProperty first, KnownProperty second)
    {
        double[]? step = LinearSystem.TrySolve(slopes, [.. errors.Select(error => -error)]);
        foreach (KnownProperty known in new[] { first, second })
        {
            if (step is not null && NumberOf(known.Property) is { } number)
            {
                step[number] = 0; // A known temperature or pressure keeps its last digit.
            }
        }

        return step;
    }

    /// <summary>The number of the unknown that a property is itself, or null for the properties that follow from the unknowns.</summary>
    private int? NumberOf(Property property) => property switch
    {
        Property.Temperature => solver.LogTemperature,
        Property.Pressure => solver.LogPressure,
        _ => null,
    };

    /// <summary>Returns the errors of all N + 3 equations and their derivatives with respect to the unknowns.</summary>
    private (double[] Errors, double[,] Slopes) Linearise(PhasePair pair, KnownProperty first, KnownProperty second)
    {
        (double[] ofEquilibrium, double[,] slopesOfEquilibrium) = solver.Linearise(pair);
        var slopes = new double[_count + 3, _count + 3];
        Array.Copy(slopesOfEquilibrium, slopes, slopesOfEquilibrium.Length);
        var properties = new PairProperties(pair);
        double[] errors =
        [
            .. ofEquilibrium,
            LineariseProperty(slopes, _count + 1, pair, properties, first),
            LineariseProperty(slopes, _count + 2, pair, properties, second),
        ];
        return (errors, slopes);
    }

    /// <summary>Writes the slopes of the equation "this property has its wanted value" into a row, and returns its error.</summary>
    private double LineariseProperty(
        double[,] slopes, int row, PhasePair pair, PairProperties properties, KnownProperty wanted)
    {
        if (NumberOf(wanted.Property) is { } number)
        {
            slopes[row, number] = 1;
            return 0;
        }

        // The errors are numbers of about the size of those of ln f_i: energies are divided by R·T, and volumes by the wanted one.
        double gasConstant = pair.Liquid.Mixture.Equation.GasConstant;
        (double value, double unit) = wanted.Property switch
        {
            Property.MolarDensity => (1 / wanted.Value, 1 / wanted.Value),
            Property.MolarEntropy => (wanted.Value, gasConstant),
            _ => (wanted.Value, gasConstant * pair.Temperature),
        };
        PairProperty property = properties.Of(wanted.Property);
        slopes[row, solver.LogTemperature] = property.PerTemperature * pair.Temperature / unit;
        slopes[row, solver.LogPressure] = property.PerPressure * pair.Pressure / unit;
        for (int i = 0; i < _count; i++)
        {
            // The vapour contains Q·y_i of a component. This amount changes with ln K_i and Q as follows.
            double perQuality = pair.Liquid.Composition[i] * pair.Vapour.Composition[i] / whole[i];
            double perLogRatio = pair.Quality * (1 - pair.Quality) * perQuality;
            slopes[row, i] = property.PerEvaporation[i] * perLogRatio / unit;
            slopes[row, solver.Quality] += property.PerEvaporation[i] * perQuality / unit;
        }

        return (property.Value - value) / unit;
    }
}
