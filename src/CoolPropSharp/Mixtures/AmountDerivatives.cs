namespace CoolPropSharp.Mixtures;

/// <summary>
/// The derivatives of tau or delta by the amounts n_i at constant temperature and volume, for a total amount of 1 mol: how
/// the variable changes when a little of one component is added.
/// </summary>
/// <remarks>
/// With amounts, the condition that the mole fractions add up to 1 disappears: x_k = n_k / sum(n) fulfils it by itself. The
/// results no longer depend on the convention for derivatives with respect to mole fractions.
/// </remarks>
internal sealed class AmountDerivatives
{
    private readonly double[,]? _second;
    private readonly double[,,]? _third;

    private AmountDerivatives(double[] first, double[,]? second, double[,,]? third)
    {
        First = first;
        _second = second;
        _third = third;
    }

    /// <summary>The derivative by n_i at [i].</summary>
    public double[] First { get; }

    /// <summary>The derivative by n_i and n_j at [i, j].</summary>
    public double[,] Second => _second ?? throw NotRequested(nameof(Second));

    /// <summary>The derivative by n_i, n_j and n_k at [i, j, k].</summary>
    public double[,,] Third => _third ?? throw NotRequested(nameof(Third));

    /// <summary>Those of tau = T_r / T.</summary>
    /// <param name="tau">Its value.</param>
    /// <param name="reducingTemperature">T_r with its derivatives up to <paramref name="order"/>.</param>
    /// <param name="x">The composition.</param>
    /// <param name="order">The highest order that is wanted.</param>
    public static AmountDerivatives OfTau(
        double tau, CompositionFunction reducingTemperature, ReadOnlySpan<double> x, CompositionOrder order) =>
        OfFunction(reducingTemperature, tau / reducingTemperature.Value, x, order);

    /// <summary>Those of delta = n·v_r / V. The total amount n is a factor of its own, which adds terms by the product rule.</summary>
    /// <param name="delta">Its value.</param>
    /// <param name="reducingVolume">v_r with its derivatives up to <paramref name="order"/>.</param>
    /// <param name="x">The composition.</param>
    /// <param name="order">The highest order that is wanted.</param>
    public static AmountDerivatives OfDelta(
        double delta, CompositionFunction reducingVolume, ReadOnlySpan<double> x, CompositionOrder order)
    {
        AmountDerivatives volume = OfFunction(reducingVolume, delta / reducingVolume.Value, x, order);
        int count = x.Length;
        var first = new double[count];
        double[,]? second = volume._second is null ? null : new double[count, count];
        double[,,]? third = volume._third is null ? null : new double[count, count, count];
        for (int i = 0; i < count; i++)
        {
            first[i] = delta + volume.First[i];
            for (int j = 0; second is not null && j < count; j++)
            {
                second[i, j] = volume.First[i] + volume.First[j] + volume.Second[i, j];
                for (int k = 0; third is not null && k < count; k++)
                {
                    third[i, j, k] =
                        volume.Second[i, j] + volume.Second[i, k] + volume.Second[j, k] + volume.Third[i, j, k];
                }
            }
        }

        return new AmountDerivatives(first, second, third);
    }

    /// <summary>
    /// The derivatives of factor·g(n / sum(n)), a function of the mole fractions seen as one of the amounts. They follow from the
    /// chain rule. In it, the derivative of x_k by n_i is 1 - x_k for k = i and -x_k otherwise.
    /// </summary>
    private static AmountDerivatives OfFunction(
        CompositionFunction g, double factor, ReadOnlySpan<double> x, CompositionOrder order)
    {
        int count = x.Length;
        double slope = Average(g.First, x);
        var first = new double[count];
        for (int i = 0; i < count; i++)
        {
            first[i] = factor * (g.First[i] - slope);
        }

        if (order < CompositionOrder.Second)
        {
            return new AmountDerivatives(first, null, null);
        }

        double[] matrix = RowAverages(g.Second, x);
        double matrixTwice = Average(matrix, x);
        var second = new double[count, count];
        for (int i = 0; i < count; i++)
        {
            for (int j = 0; j < count; j++)
            {
                second[i, j] = factor * (g.Second[i, j] - matrix[i] - matrix[j] + matrixTwice
                    - g.First[i] - g.First[j] + 2 * slope);
            }
        }

        return new AmountDerivatives(
            first, second, order < CompositionOrder.Third ? null : ThirdOfFunction(g, factor, x));
    }

    private static double[,,] ThirdOfFunction(CompositionFunction g, double factor, ReadOnlySpan<double> x)
    {
        double slope = Average(g.First, x);
        double[] matrix = RowAverages(g.Second, x);
        double matrixTwice = Average(matrix, x);
        double[,] cube = LineAverages(g.Third, x);
        double[] cubeTwice = RowAverages(cube, x);
        double cubeThrice = Average(cubeTwice, x);
        int count = x.Length;
        var third = new double[count, count, count];
        for (int i = 0; i < count; i++)
        {
            for (int j = 0; j < count; j++)
            {
                for (int k = 0; k < count; k++)
                {
                    third[i, j, k] = factor * (g.Third[i, j, k] - cube[i, j] - cube[i, k] - cube[j, k]
                        + cubeTwice[i] + cubeTwice[j] + cubeTwice[k] - cubeThrice
                        - 2 * (g.Second[i, j] + g.Second[i, k] + g.Second[j, k])
                        + 4 * (matrix[i] + matrix[j] + matrix[k]) - 6 * matrixTwice
                        + 2 * (g.First[i] + g.First[j] + g.First[k]) - 6 * slope);
                }
            }
        }

        return third;
    }

    /// <summary>The average of some numbers, weighted with the mole fractions.</summary>
    private static double Average(ReadOnlySpan<double> values, ReadOnlySpan<double> x)
    {
        double sum = 0;
        for (int i = 0; i < x.Length; i++)
        {
            sum += x[i] * values[i];
        }

        return sum;
    }

    /// <summary>The average of each row of a matrix.</summary>
    private static double[] RowAverages(double[,] matrix, ReadOnlySpan<double> x)
    {
        var averages = new double[x.Length];
        for (int i = 0; i < x.Length; i++)
        {
            for (int k = 0; k < x.Length; k++)
            {
                averages[i] += x[k] * matrix[i, k];
            }
        }

        return averages;
    }

    /// <summary>The average over the last index.</summary>
    private static double[,] LineAverages(double[,,] cube, ReadOnlySpan<double> x)
    {
        var averages = new double[x.Length, x.Length];
        for (int i = 0; i < x.Length; i++)
        {
            for (int j = 0; j < x.Length; j++)
            {
                for (int k = 0; k < x.Length; k++)
                {
                    averages[i, j] += x[k] * cube[i, j, k];
                }
            }
        }

        return averages;
    }

    private static InvalidOperationException NotRequested(string order) =>
        new($"The derivatives of order '{order}' were not requested.");
}
