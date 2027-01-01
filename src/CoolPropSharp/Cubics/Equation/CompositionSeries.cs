using CoolPropSharp.Mixtures;

namespace CoolPropSharp.Cubics;

/// <summary>
/// A function of the mole fractions and of one more variable, with its derivatives with respect to both.
/// </summary>
/// <remarks>
/// <para>
/// Like <see cref="PowerSeries"/>, it can be added, multiplied and passed through a logarithm, and the derivatives follow. All
/// mole fractions are varied independently, see <see cref="IMixtureEquation"/>.
/// </para>
/// <para>
/// Only the derivatives up to <see cref="Order"/> are calculated. Both halves of the symmetric arrays are filled.
/// </para>
/// </remarks>
internal sealed class CompositionSeries
{
    private readonly PowerSeries[] _first = [];

    // One entry after the other, the last index fastest. This is faster than arrays with two or three dimensions.
    private readonly PowerSeries[] _second = [];
    private readonly PowerSeries[] _third = [];

    /// <param name="order">The highest order that is needed.</param>
    /// <param name="componentCount">The number of mole fractions.</param>
    /// <param name="value">The function itself.</param>
    /// <param name="first">Returns the derivative by x_i.</param>
    /// <param name="second">Returns the derivative by x_i and x_j. It is only asked for i &lt;= j.</param>
    /// <param name="third">Returns the derivative by x_i, x_j and x_k. It is only asked for i &lt;= j &lt;= k.</param>
    public CompositionSeries(
        CompositionOrder order,
        int componentCount,
        PowerSeries value,
        Func<int, PowerSeries> first,
        Func<int, int, PowerSeries> second,
        Func<int, int, int, PowerSeries> third)
    {
        Order = order;
        ComponentCount = componentCount;
        Value = value;

        if (order >= CompositionOrder.First)
        {
            _first = new PowerSeries[componentCount];
            for (int i = 0; i < componentCount; i++)
            {
                _first[i] = first(i);
            }
        }

        _second = order >= CompositionOrder.Second ? SymmetricMatrix(componentCount, second) : [];
        _third = order >= CompositionOrder.Third ? SymmetricCube(componentCount, third) : [];
    }

    /// <summary>The highest order of the derivatives with respect to mole fractions.</summary>
    public CompositionOrder Order { get; }

    public int ComponentCount { get; }

    /// <summary>The function itself.</summary>
    public PowerSeries Value { get; }

    /// <summary>The sum of x_i·c_i.</summary>
    /// <param name="fractions">The mole fractions x_i.</param>
    /// <param name="order">The highest order that is needed.</param>
    /// <param name="coefficient">Returns c_i.</param>
    public static CompositionSeries Linear(
        ReadOnlySpan<double> fractions, CompositionOrder order, Func<int, PowerSeries> coefficient)
    {
        var sum = new PowerSeries();
        for (int i = 0; i < fractions.Length; i++)
        {
            sum += fractions[i] * coefficient(i);
        }

        return new CompositionSeries(
            order, fractions.Length, sum, coefficient, (_, _) => default, (_, _, _) => default);
    }

    /// <summary>The sum of x_i·x_j·c_ij, where c_ij = c_ji.</summary>
    /// <param name="fractions">The mole fractions x_i.</param>
    /// <param name="order">The highest order that is needed.</param>
    /// <param name="coefficient">Returns c_ij.</param>
    public static CompositionSeries Quadratic(
        ReadOnlySpan<double> fractions, CompositionOrder order, Func<int, int, PowerSeries> coefficient)
    {
        var sum = new PowerSeries();
        var halfOfFirst = new PowerSeries[fractions.Length];
        for (int i = 0; i < fractions.Length; i++)
        {
            for (int j = 0; j < fractions.Length; j++)
            {
                halfOfFirst[i] += fractions[j] * coefficient(i, j);
            }

            sum += fractions[i] * halfOfFirst[i];
        }

        return new CompositionSeries(
            order, fractions.Length, sum, i => 2 * halfOfFirst[i], (i, j) => 2 * coefficient(i, j), (_, _, _) => default);
    }

    /// <summary>The derivative by x_i.</summary>
    public PowerSeries First(int i) => _first[i];

    /// <summary>The derivative by x_i and x_j.</summary>
    public PowerSeries Second(int i, int j) => _second[i * ComponentCount + j];

    /// <summary>The derivative by x_i, x_j and x_k.</summary>
    public PowerSeries Third(int i, int j, int k) => _third[(i * ComponentCount + j) * ComponentCount + k];

    public static CompositionSeries operator +(CompositionSeries a, CompositionSeries b) => new(
        a.Order,
        a.ComponentCount,
        a.Value + b.Value,
        i => a.First(i) + b.First(i),
        (i, j) => a.Second(i, j) + b.Second(i, j),
        (i, j, k) => a.Third(i, j, k) + b.Third(i, j, k));

    public static CompositionSeries operator -(CompositionSeries a, CompositionSeries b) => new(
        a.Order,
        a.ComponentCount,
        a.Value - b.Value,
        i => a.First(i) - b.First(i),
        (i, j) => a.Second(i, j) - b.Second(i, j),
        (i, j, k) => a.Third(i, j, k) - b.Third(i, j, k));

    public static CompositionSeries operator *(double factor, CompositionSeries a) => new(
        a.Order,
        a.ComponentCount,
        factor * a.Value,
        i => factor * a.First(i),
        (i, j) => factor * a.Second(i, j),
        (i, j, k) => factor * a.Third(i, j, k));

    /// <summary>The product with a factor that does not depend on the composition.</summary>
    public static CompositionSeries operator *(PowerSeries factor, CompositionSeries a) => new(
        a.Order,
        a.ComponentCount,
        factor * a.Value,
        i => factor * a.First(i),
        (i, j) => factor * a.Second(i, j),
        (i, j, k) => factor * a.Third(i, j, k));

    public static CompositionSeries operator *(CompositionSeries a, CompositionSeries b) => new(
        a.Order,
        a.ComponentCount,
        a.Value * b.Value,
        i => a.First(i) * b.Value + a.Value * b.First(i),
        (i, j) => a.Second(i, j) * b.Value + a.First(i) * b.First(j) + a.First(j) * b.First(i) + a.Value * b.Second(i, j),
        (i, j, k) => a.Third(i, j, k) * b.Value + a.Value * b.Third(i, j, k)
            + a.Second(i, j) * b.First(k) + a.Second(i, k) * b.First(j) + a.Second(j, k) * b.First(i)
            + a.First(i) * b.Second(j, k) + a.First(j) * b.Second(i, k) + a.First(k) * b.Second(i, j));

    /// <summary>The natural logarithm of this function.</summary>
    public CompositionSeries Log()
    {
        PowerSeries inverse = Value.Reciprocal();
        PowerSeries square = inverse * inverse;
        return Apply(Value.Log(), inverse, -square, 2 * square * inverse);
    }

    /// <summary>The chain rule for f(g), where g is this function and f is known by its value and derivatives.</summary>
    private CompositionSeries Apply(PowerSeries value, PowerSeries first, PowerSeries second, PowerSeries third) => new(
        Order,
        ComponentCount,
        value,
        i => first * First(i),
        (i, j) => second * First(i) * First(j) + first * Second(i, j),
        (i, j, k) => third * First(i) * First(j) * First(k)
            + second * (Second(i, j) * First(k) + Second(i, k) * First(j) + Second(j, k) * First(i))
            + first * Third(i, j, k));

    private static PowerSeries[] SymmetricMatrix(int n, Func<int, int, PowerSeries> entry)
    {
        var matrix = new PowerSeries[n * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = i; j < n; j++)
            {
                matrix[i * n + j] = matrix[j * n + i] = entry(i, j);
            }
        }

        return matrix;
    }

    private static PowerSeries[] SymmetricCube(int n, Func<int, int, int, PowerSeries> entry)
    {
        int At(int i, int j, int k) => (i * n + j) * n + k;
        var cube = new PowerSeries[n * n * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = i; j < n; j++)
            {
                for (int k = j; k < n; k++)
                {
                    cube[At(i, j, k)] = cube[At(i, k, j)] = cube[At(j, i, k)] = cube[At(j, k, i)] = cube[At(k, i, j)] =
                        cube[At(k, j, i)] = entry(i, j, k);
                }
            }
        }

        return cube;
    }
}
