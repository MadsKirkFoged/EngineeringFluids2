using System.Collections.Immutable;

namespace CoolPropSharp.Mixtures.MultiFluid;

/// <summary>
/// The mixing rule for the reducing temperature and, in the same form, for the reducing molar volume:
/// <code>
/// Y(x) = sum_i x_i²·Y_i + sum_{i &lt; j} 2·beta_ij·gamma_ij·Y_ij · x_i·x_j·(x_i + x_j) / (beta_ij²·x_i + x_j)
/// </code>
/// </summary>
/// <remarks>
/// O. Kunz and W. Wagner, J. Chem. Eng. Data 57 (2012) 3032, equations 16 and 17. Y_i belongs to a component, and Y_ij is a
/// mean of Y_i and Y_j. With beta = gamma = 1 only the kind of mean decides.
/// </remarks>
internal sealed class ReducingFunction
{
    private readonly ImmutableArray<double> _componentValues;
    private readonly ImmutableArray<Pair> _pairs;

    /// <param name="componentValues">Y_i of each component.</param>
    /// <param name="pairs">Every pair of components, once.</param>
    public ReducingFunction(ImmutableArray<double> componentValues, IEnumerable<Pair> pairs)
    {
        _componentValues = componentValues;
        _pairs = [.. pairs];
    }

    /// <summary>The value for a composition.</summary>
    public double ValueAt(ReadOnlySpan<double> x)
    {
        double sum = 0;
        for (int i = 0; i < x.Length; i++)
        {
            sum += x[i] * x[i] * _componentValues[i];
        }

        foreach (Pair pair in _pairs)
        {
            sum += pair.Factor * PairFunction.At(x[pair.I], x[pair.J], pair.BetaSquared).Value;
        }

        return sum;
    }

    /// <summary>The value for a composition with its derivatives up to an order.</summary>
    /// <exception cref="ArgumentException">
    /// Second or third derivatives are wanted, but two components are absent. The function has a kink there.
    /// </exception>
    public CompositionFunction At(ReadOnlySpan<double> x, CompositionOrder order) => new(
        ValueAt(x),
        order >= CompositionOrder.First ? FirstDerivatives(x) : null,
        order >= CompositionOrder.Second ? SecondDerivatives(x) : null,
        order >= CompositionOrder.Third ? ThirdDerivatives(x) : null);

    private double[] FirstDerivatives(ReadOnlySpan<double> x)
    {
        var result = new double[x.Length];
        for (int i = 0; i < x.Length; i++)
        {
            result[i] = 2 * x[i] * _componentValues[i];
        }

        foreach (Pair pair in _pairs)
        {
            PairFunction f = PairFunction.At(x[pair.I], x[pair.J], pair.BetaSquared);
            result[pair.I] += pair.Factor * f.First.X;
            result[pair.J] += pair.Factor * f.First.Y;
        }

        return result;
    }

    private double[,] SecondDerivatives(ReadOnlySpan<double> x)
    {
        var result = new double[x.Length, x.Length];
        for (int i = 0; i < x.Length; i++)
        {
            result[i, i] = 2 * _componentValues[i];
        }

        foreach (Pair pair in _pairs)
        {
            (int i, int j) = (pair.I, pair.J);
            ThrowIfBothAreAbsent(x[i], x[j]);
            (double xx, double xy, double yy) = PairFunction.At(x[i], x[j], pair.BetaSquared).Second;
            result[i, i] += pair.Factor * xx;
            result[j, j] += pair.Factor * yy;
            result[i, j] = result[j, i] = pair.Factor * xy;
        }

        return result;
    }

    /// <summary>A derivative by three different mole fractions is zero, because every term depends on two at most.</summary>
    private double[,,] ThirdDerivatives(ReadOnlySpan<double> x)
    {
        var result = new double[x.Length, x.Length, x.Length];
        foreach (Pair pair in _pairs)
        {
            (int i, int j) = (pair.I, pair.J);
            (double xxx, double xxy, double xyy, double yyy) = PairFunction.At(x[i], x[j], pair.BetaSquared).Third;
            result[i, i, i] += pair.Factor * xxx;
            result[j, j, j] += pair.Factor * yyy;
            result[i, i, j] = result[i, j, i] = result[j, i, i] = pair.Factor * xxy;
            result[i, j, j] = result[j, i, j] = result[j, j, i] = pair.Factor * xyy;
        }

        return result;
    }

    private static void ThrowIfBothAreAbsent(double xi, double xj)
    {
        if (xi == 0 && xj == 0)
        {
            throw new ArgumentException(
                "The second derivatives of the reducing state do not exist where two components are absent. Leave out "
                + "absent components first.");
        }
    }

    /// <summary>What the mixing rule needs to know about two components.</summary>
    /// <param name="I">Index of the component whose mole fraction is multiplied by beta².</param>
    /// <param name="J">Index of the other one.</param>
    /// <param name="Factor">2·beta·gamma·Y_ij.</param>
    /// <param name="BetaSquared">beta².</param>
    public readonly record struct Pair(int I, int J, double Factor, double BetaSquared)
    {
        public static Pair Create(int i, int j, double beta, double gamma, double mean) =>
            new(i, j, 2 * beta * gamma * mean, beta * beta);
    }
}
