using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using CoolPropSharp.Numerics;

namespace CoolPropSharp;

/// <summary>
/// The mole fractions of the components of a mixture, in the order in which the components of the model are listed.
/// </summary>
/// <remarks>
/// A composition never changes. Its fractions are between 0 and 1 and add up to 1. CoolProp does not check the sum,
/// although every result is wrong when it differs from 1; see section 6.2 of docs/behaviour/10.
/// </remarks>
public sealed class Composition : IReadOnlyList<double>
{
    /// <summary>
    /// How far the sum may differ from 1. This allows for rounding in the last digits, but not for a forgotten component.
    /// </summary>
    private const double AllowedDeviationOfSum = 1e-9;

    /// <summary>A component with a smaller mole fraction has no influence on any digit of a result.</summary>
    internal const double NegligibleFraction = 10 * DoublePrecision.MachineEpsilon;

    private readonly ImmutableArray<double> _fractions;

    /// <param name="moleFractions">One fraction in mol/mol for each component.</param>
    /// <exception cref="ArgumentException">
    /// A fraction is not between 0 and 1, or their sum is not 1. Use <see cref="FromAmounts"/> for other numbers.
    /// </exception>
    public Composition(params ReadOnlySpan<double> moleFractions)
    {
        double sum = 0;
        foreach (double fraction in moleFractions)
        {
            if (fraction is not (>= 0 and <= 1))
            {
                throw new ArgumentException(InvariantText.Of($"The mole fraction {fraction} is not between 0 and 1."));
            }

            sum += fraction;
        }

        if (Math.Abs(sum - 1) > AllowedDeviationOfSum)
        {
            throw new ArgumentException(
                InvariantText.Of($"The mole fractions add up to {sum} instead of 1. If only their ratio is known, use "
                + $"{nameof(Composition)}.{nameof(FromAmounts)}."));
        }

        _fractions = [.. moleFractions];
    }

    /// <summary>The composition of a mixture that contains only one of its components.</summary>
    /// <param name="component">Index of the component.</param>
    /// <param name="count">The number of all components.</param>
    internal static Composition OfOne(int component, int count) =>
        new([.. Enumerable.Range(0, count).Select(i => i == component ? 1.0 : 0.0)]);

    /// <summary>The number of components.</summary>
    public int Count => _fractions.Length;

    /// <summary>The mole fraction of one component in mol/mol.</summary>
    /// <param name="component">Index of the component, starting with 0.</param>
    public double this[int component] => _fractions[component];

    /// <summary>
    /// Creates a composition from amounts whose ratio counts, for example 78, 21 and 1 mol. They are divided by their sum.
    /// </summary>
    /// <param name="amounts">The amount of each component, in any unit that counts molecules.</param>
    /// <exception cref="ArgumentException">An amount is negative or not a number, or all are zero.</exception>
    public static Composition FromAmounts(params ReadOnlySpan<double> amounts)
    {
        double sum = 0;
        foreach (double amount in amounts)
        {
            sum += amount >= 0
                ? amount
                : throw new ArgumentException(InvariantText.Of($"The amount {amount} is not a positive number."));
        }

        if (sum == 0 || !double.IsFinite(sum))
        {
            throw new ArgumentException(InvariantText.Of($"A mixture cannot have a total amount of {sum}."));
        }

        var fractions = new double[amounts.Length];
        for (int i = 0; i < fractions.Length; i++)
        {
            fractions[i] = amounts[i] / sum;
        }

        return new Composition(fractions);
    }

    /// <summary>Creates a composition from masses or mass fractions. Only their ratio counts.</summary>
    /// <param name="masses">The mass of each component, in any unit.</param>
    /// <param name="molarMasses">The molar mass of each component, in any unit.</param>
    /// <exception cref="ArgumentException">A mass is negative or not a number, or the lengths differ.</exception>
    public static Composition FromMasses(ReadOnlySpan<double> masses, ReadOnlySpan<double> molarMasses)
    {
        if (masses.Length != molarMasses.Length)
        {
            throw new ArgumentException($"There are {masses.Length} masses, but {molarMasses.Length} molar masses.");
        }

        var amounts = new double[masses.Length];
        for (int i = 0; i < amounts.Length; i++)
        {
            amounts[i] = masses[i] / molarMasses[i];
        }

        return FromAmounts(amounts);
    }

    /// <summary>
    /// Returns the average of a property of the components, weighted with the mole fractions. For the molar masses this is
    /// the molar mass of the mixture.
    /// </summary>
    /// <param name="valueOfComponent">Returns the value of the component with a given index.</param>
    public double Average(Func<int, double> valueOfComponent)
    {
        ArgumentNullException.ThrowIfNull(valueOfComponent);
        double sum = 0;
        for (int i = 0; i < Count; i++)
        {
            sum += _fractions[i] * valueOfComponent(i);
        }

        return sum;
    }

    /// <summary>
    /// Indices of the components that are really there. Searches for phases leave out the others, which have no influence but
    /// would disturb them.
    /// </summary>
    internal int[] PresentComponents() =>
        [.. Enumerable.Range(0, Count).Where(component => _fractions[component] > NegligibleFraction)];

    /// <summary>The mole fractions as contiguous memory, for calculations.</summary>
    public ReadOnlySpan<double> AsSpan() => _fractions.AsSpan();

    /// <inheritdoc/>
    public IEnumerator<double> GetEnumerator() => ((IEnumerable<double>)_fractions).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The fractions, for example "[0.9, 0.1]".</summary>
    public override string ToString() =>
        $"[{string.Join(", ", _fractions.Select(fraction => fraction.ToString(CultureInfo.InvariantCulture)))}]";
}
