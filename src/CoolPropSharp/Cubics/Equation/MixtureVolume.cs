using CoolPropSharp.Mixtures;

namespace CoolPropSharp.Cubics;

/// <summary>
/// A volume in m³/mol that depends on the composition alone, such as the covolume, with its derivatives with respect to the
/// mole fractions.
/// </summary>
/// <remarks>
/// The volumes of a cubic equation are polynomials of degree one or two in the mole fractions, so there is no third derivative.
/// They are plain numbers and not series, because temperature and density do not change them. That saves most of the work for a
/// mixture.
/// </remarks>
internal sealed class MixtureVolume
{
    private readonly double[] _first;

    /// <summary>The second derivatives, or null if all are zero.</summary>
    private readonly double[,]? _second;

    private MixtureVolume(double value, double[] first, double[,]? second)
    {
        Value = value;
        _first = first;
        _second = second;
    }

    /// <summary>The volume itself in m³/mol.</summary>
    public double Value { get; }

    private int ComponentCount => _first.Length;

    /// <summary>The sum of x_i·v_i.</summary>
    /// <param name="fractions">The mole fractions x_i.</param>
    /// <param name="ofComponent">Returns v_i.</param>
    public static MixtureVolume Linear(ReadOnlySpan<double> fractions, Func<int, double> ofComponent)
    {
        double sum = 0;
        var first = new double[fractions.Length];
        for (int i = 0; i < fractions.Length; i++)
        {
            first[i] = ofComponent(i);
            sum += fractions[i] * first[i];
        }

        return new MixtureVolume(sum, first, second: null);
    }

    /// <summary>The sum of x_i·x_j·v_ij, where v_ij = v_ji.</summary>
    /// <param name="fractions">The mole fractions x_i.</param>
    /// <param name="ofPair">Returns v_ij.</param>
    public static MixtureVolume Quadratic(ReadOnlySpan<double> fractions, Func<int, int, double> ofPair)
    {
        int n = fractions.Length;
        double sum = 0;
        var first = new double[n];
        var second = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                second[i, j] = 2 * ofPair(i, j);
                first[i] += fractions[j] * second[i, j];
            }

            sum += fractions[i] * first[i] / 2;
        }

        return new MixtureVolume(sum, first, second);
    }

    /// <summary>Returns factorOfA·a + factorOfB·b.</summary>
    public static MixtureVolume Combine(double factorOfA, MixtureVolume a, double factorOfB, MixtureVolume b)
    {
        int n = a.ComponentCount;
        var first = new double[n];
        for (int i = 0; i < n; i++)
        {
            first[i] = factorOfA * a._first[i] + factorOfB * b._first[i];
        }

        double[,]? second = a._second is null && b._second is null ? null : new double[n, n];
        for (int i = 0; second is not null && i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                second[i, j] = factorOfA * a.Second(i, j) + factorOfB * b.Second(i, j);
            }
        }

        return new MixtureVolume(factorOfA * a.Value + factorOfB * b.Value, first, second);
    }

    /// <summary>The volume as a function that does not depend on the other variable.</summary>
    /// <param name="order">The highest order that is needed.</param>
    public CompositionSeries ToSeries(CompositionOrder order) => new(
        order,
        ComponentCount,
        PowerSeries.Constant(Value),
        i => PowerSeries.Constant(_first[i]),
        (i, j) => PowerSeries.Constant(Second(i, j)),
        (_, _, _) => default);

    /// <summary>ln(1 + v·rho) for this volume v, as a function of the density rho.</summary>
    /// <param name="density">rho in mol/m³.</param>
    /// <param name="order">The highest order that is needed.</param>
    public CompositionSeries LogOfOnePlusProductWith(double density, CompositionOrder order)
    {
        // The derivatives of ln(1 + v·rho) by v are q, -q² and 2·q³ with q = rho / (1 + v·rho). The chain rule gives those by x_i.
        PowerSeries q = order >= CompositionOrder.First ? PowerSeries.RatioToOnePlus(Value, density) : default;
        PowerSeries second = order >= CompositionOrder.Second ? -(q * q) : default;
        PowerSeries third = order >= CompositionOrder.Third ? -2 * (second * q) : default;
        return new CompositionSeries(
            order,
            ComponentCount,
            PowerSeries.LogOfOnePlus(Value, density),
            i => _first[i] * q,
            (i, j) => _first[i] * _first[j] * second + Second(i, j) * q,
            (i, j, k) => _first[i] * _first[j] * _first[k] * third
                + (Second(i, j) * _first[k] + Second(i, k) * _first[j] + Second(j, k) * _first[i]) * second);
    }

    /// <summary>Returns a function divided by this volume.</summary>
    /// <remarks>
    /// The rules follow from quotient·v = dividend. If this is differentiated, only the last term has the wanted derivative of
    /// the quotient, and the others are known already.
    /// </remarks>
    public CompositionSeries Divide(CompositionSeries dividend)
    {
        double inverse = 1 / Value;
        PowerSeries value = inverse * dividend.Value;
        var first = new PowerSeries[dividend.Order >= CompositionOrder.First ? ComponentCount : 0];
        for (int i = 0; i < first.Length; i++)
        {
            first[i] = inverse * (dividend.First(i) - _first[i] * value);
        }

        PowerSeries SecondOf(int i, int j) => inverse * (dividend.Second(i, j)
            - (_first[j] * first[i] + _first[i] * first[j] + Second(i, j) * value));

        return new CompositionSeries(
            dividend.Order,
            ComponentCount,
            value,
            i => first[i],
            SecondOf,
            (i, j, k) => inverse * (dividend.Third(i, j, k)
                - (_first[k] * SecondOf(i, j) + _first[j] * SecondOf(i, k) + _first[i] * SecondOf(j, k))
                - (Second(j, k) * first[i] + Second(i, k) * first[j] + Second(i, j) * first[k])));
    }

    private double Second(int i, int j) => _second is null ? 0 : _second[i, j];
}
