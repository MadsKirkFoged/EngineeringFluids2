using System.Collections.Immutable;

namespace CoolPropSharp.Helmholtz;

/// <summary>A Helmholtz energy that is ready for fast calculations. See <see cref="SummandTable"/>.</summary>
/// <remarks>
/// The sum of the parts of a mixture remembers the last temperature. The searches for a gas, for a liquid and for the fugacities
/// of a trial phase follow each other at the same one, and each of them creates its own <see cref="EquationAtTemperature"/>. A
/// pure fluid does not need this, and many threads that share it would disturb each other.
/// </remarks>
/// <param name="table">The arrangement of the summands.</param>
/// <param name="weights">The number by which each energy in the table is multiplied, or null if that is 1.</param>
/// <param name="otherTerms">The terms that are no sum of products, and the numbers they are multiplied by.</param>
internal sealed class PreparedEnergy(
    SummandTable table, double[]? weights, ImmutableArray<(IHelmholtzTerm Term, double Factor)> otherTerms)
{
    /// <summary>
    /// Several threads can use the object at once. That is safe without a lock: the reference is replaced in one step, and
    /// <see cref="At"/> compares the temperature before it uses the object.
    /// </summary>
    private EnergyAtTemperature? _last;

    /// <summary>Calculates everything that depends on the temperature alone.</summary>
    /// <param name="tau">Inverse reduced temperature, T_reducing / T. Must be positive.</param>
    public EnergyAtTemperature At(double tau)
    {
        if (weights is null)
        {
            return new EnergyAtTemperature(table, weights, otherTerms, tau);
        }

        if (_last is { } last && last.Tau == tau)
        {
            return last;
        }

        var energy = new EnergyAtTemperature(table, weights, otherTerms, tau);
        _last = energy;
        return energy;
    }
}
