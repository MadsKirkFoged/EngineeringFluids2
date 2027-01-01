using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>
/// The terms of the <see cref="DetailEquation"/> as functions of tau and delta, and the number by which the composition
/// multiplies each of them.
/// </summary>
/// <remarks>
/// The first 18 terms are proportional to the density. They belong to the second virial coefficient. The terms 13 to 18 occur
/// again with an exponential, together with all others. To keep B the second virial coefficient, what they have at low density is
/// subtracted from the first ones.
/// </remarks>
internal static class DetailWeights
{
    /// <summary>The number of terms of the second virial coefficient.</summary>
    public const int VirialTermCount = 18;

    /// <summary>Index of the first term that also occurs with an exponential, term 13 of the publication.</summary>
    private const int FirstDenseTerm = 12;

    /// <summary>Creates each term with its coefficient: first those of the virial coefficient, then those of the dense gas.</summary>
    public static IEnumerable<HelmholtzEnergy> CreateTerms(ImmutableArray<DetailTerm> terms)
    {
        const double AnyTemperature = 1; // Exponential terms do not use it.
        IEnumerable<DetailTerm> virial = terms.Take(VirialTermCount).Select(term => term with { K = 0 });
        return virial.Concat(terms.Skip(FirstDenseTerm)).Select(term => HelmholtzEnergyFactory.Create(
            [new ExponentialTermData([ExponentialCoefficients.WithDensityDecay(term.A, term.B, term.U, term.K)])],
            AnyTemperature));
    }

    /// <summary>The weight of each term.</summary>
    /// <param name="terms">The published terms.</param>
    /// <param name="mixture">The parameters of the mixture.</param>
    public static double[] Of(ImmutableArray<DetailTerm> terms, DetailParameters mixture)
    {
        var weights = new double[VirialTermCount + terms.Length - FirstDenseTerm];
        for (int n = 0; n < VirialTermCount; n++)
        {
            weights[n] = mixture.Virials[n] / (mixture.Volume * Math.Pow(mixture.Energy, terms[n].U));
        }

        for (int n = FirstDenseTerm; n < terms.Length; n++)
        {
            double factor = terms[n].Factor switch
            {
                DetailFactor.Orientation => mixture.Orientation,
                DetailFactor.Quadrupole => mixture.Quadrupole * mixture.Quadrupole,
                DetailFactor.HighTemperature => mixture.HighTemperature,
                _ => 1,
            };
            AddDenseTerm(weights, n, factor);
        }

        return weights;
    }

    /// <summary>The derivative of each weight by a mole fraction.</summary>
    /// <param name="terms">The published terms.</param>
    /// <param name="mixture">The parameters of the mixture.</param>
    /// <param name="slope">Their derivatives by the mole fraction.</param>
    public static double[] DerivativesOf(
        ImmutableArray<DetailTerm> terms, DetailParameters mixture, DetailParameters slope)
    {
        var weights = new double[VirialTermCount + terms.Length - FirstDenseTerm];
        for (int n = 0; n < VirialTermCount; n++)
        {
            double relative = slope.Volume / mixture.Volume + terms[n].U * slope.Energy / mixture.Energy;
            weights[n] = (slope.Virials[n] - mixture.Virials[n] * relative)
                / (mixture.Volume * Math.Pow(mixture.Energy, terms[n].U));
        }

        for (int n = FirstDenseTerm; n < terms.Length; n++)
        {
            double factor = terms[n].Factor switch
            {
                DetailFactor.Orientation => slope.Orientation,
                DetailFactor.Quadrupole => 2 * mixture.Quadrupole * slope.Quadrupole,
                DetailFactor.HighTemperature => slope.HighTemperature,
                _ => 0,
            };
            AddDenseTerm(weights, n, factor);
        }

        return weights;
    }

    /// <summary>Sets the weight of a term of the dense gas and subtracts its share at low density.</summary>
    private static void AddDenseTerm(double[] weights, int n, double factor)
    {
        weights[VirialTermCount + n - FirstDenseTerm] = factor;
        if (n < VirialTermCount)
        {
            weights[n] -= factor;
        }
    }
}
