using static CoolPropSharp.PcSaft.Differentiable;

namespace CoolPropSharp.PcSaft.Contributions;

/// <summary>
/// Dispersion: the attraction that all molecules exert on each other. J. Gross and G. Sadowski, Ind. Eng. Chem. Res. 40
/// (2001) 1244, equations A.10 to A.19.
/// </summary>
internal sealed class Dispersion : IContribution
{
    private static readonly UniversalSeries s_firstOrder = UniversalSeries.Read("dispersion", "first_order");
    private static readonly UniversalSeries s_secondOrder = UniversalSeries.Read("dispersion", "second_order");

    /// <inheritdoc/>
    public Differentiable EnergyOf(SegmentMixture mixture)
    {
        Differentiable m = mixture.Chains.MeanSegmentNumber;
        Differentiable eta = mixture.PackingFraction;
        Attraction attraction = mixture.Chains.Attraction;
        return -Math.PI * mixture.NumberDensity * (
            2 * Polynomial(attraction.FirstSeries, eta) * attraction.First
            + m * CompressibilityFactor(m, eta) * Polynomial(attraction.SecondSeries, eta) * attraction.Second);
    }

    /// <summary>C1, which stands for the compressibility of the hard chains (equation A.11).</summary>
    private static Differentiable CompressibilityFactor(Differentiable m, Differentiable eta)
    {
        Differentiable eta2 = eta * eta;
        Differentiable free = 1 - eta;
        Differentiable spheres = (8 * eta - 2 * eta2) / Square(Square(free));
        Differentiable chains = (20 * eta - 27 * eta2 + 12 * eta * eta2 - 2 * eta2 * eta2) / Square(free * (2 - eta));
        return 1 / (1 + m * spheres + (1 - m) * chains);
    }

    /// <summary>The part that does not depend on density.</summary>
    public sealed class Attraction
    {
        public Attraction(SegmentChains chains)
        {
            FirstSeries = s_firstOrder.CoefficientsFor(chains.MeanSegmentNumber);
            SecondSeries = s_secondOrder.CoefficientsFor(chains.MeanSegmentNumber);
            for (int i = 0; i < chains.Fractions.Length; i++)
            {
                for (int j = 0; j <= i; j++)
                {
                    double occurrences = i == j ? 1 : 2;
                    double segments = chains.Components[i].SegmentNumber * chains.Components[j].SegmentNumber;
                    Differentiable reducedEnergy = chains.DispersionEnergyBetween(i, j) / chains.Temperature;
                    Differentiable term = occurrences * segments * chains.Fractions[i] * chains.Fractions[j]
                        * Cube(chains.SegmentDiameterBetween(i, j)) * reducedEnergy;
                    First += term;
                    Second += term * reducedEnergy;
                }
            }
        }

        /// <summary>The sum of x_i x_j m_i m_j (u_ij/T) sigma_ij³ over all pairs (equation A.12).</summary>
        public Differentiable First { get; }

        /// <summary>The same with the square of u_ij/T (equation A.13).</summary>
        public Differentiable Second { get; }

        /// <summary>The coefficients of I1 for the mean segment number (equation A.16).</summary>
        public Differentiable[] FirstSeries { get; }

        /// <summary>The coefficients of I2 for the mean segment number (equation A.17).</summary>
        public Differentiable[] SecondSeries { get; }
    }
}
