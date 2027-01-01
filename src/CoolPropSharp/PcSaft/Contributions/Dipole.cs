using static CoolPropSharp.PcSaft.Differentiable;

namespace CoolPropSharp.PcSaft.Contributions;

/// <summary>
/// Dipoles: molecules with a positive and a negative end attract each other. J. Gross and J. Vrabec, AIChE J. 52 (2006)
/// 1194, equations 3 to 13.
/// </summary>
internal sealed class Dipole : IContribution
{
    /// <summary>Longer chains count as chains of this length.</summary>
    private const double LargestSegmentNumber = 2;

    /// <summary>
    /// Turns a squared dipole moment in debye², divided by m, u/k in K and sigma³ in angstrom³, into a number without
    /// unit: 1e-49 J m³ / (k · 1 angstrom³). It was calculated with k = 1.3807e-23 J/K, as were the constants of the
    /// publication.
    /// </summary>
    private const double ConversionOfSquaredMoment = 7242.702976750923;

    private static readonly UniversalSeries s_pairs = UniversalSeries.Read("dipole", "pairs");
    private static readonly UniversalSeries s_pairsWithEnergy = UniversalSeries.Read("dipole", "pairs_with_energy");
    private static readonly UniversalSeries s_triplets = UniversalSeries.Read("dipole", "triplets");

    /// <inheritdoc/>
    public Differentiable EnergyOf(SegmentMixture mixture)
    {
        Interactions interactions = mixture.Chains.Dipoles;
        if (interactions.AreAbsent)
        {
            return 0;
        }

        // The interaction of two dipoles A2 (equation 8) and of three dipoles A3 (equation 9).
        Differentiable eta = mixture.PackingFraction;
        Differentiable second = -Math.PI * mixture.NumberDensity * Polynomial(interactions.Pairs, eta);
        Differentiable third = -4.0 / 3 * Math.PI * Math.PI * Square(mixture.NumberDensity)
            * Polynomial(interactions.Triplets, eta);

        // The Padé approximation of G. Stell, J. C. Rasaiah and H. Narang, Mol. Phys. 27 (1974) 1393.
        return second / (1 - third / second);
    }

    /// <summary>
    /// The part that does not depend on density. The integrals over the distances are power series in the packing fraction. Their
    /// coefficients can be added over all pairs and triplets, so that only two series are left.
    /// </summary>
    public sealed class Interactions
    {
        public Interactions(SegmentChains chains)
        {
            Polar[] dipoles = DipolesOf(chains);
            AreAbsent = dipoles.Length == 0;
            foreach (Polar a in dipoles)
            {
                foreach (Polar b in dipoles)
                {
                    AddPair(chains, a, b);
                    foreach (Polar c in dipoles)
                    {
                        AddTriplet(chains, a, b, c);
                    }
                }
            }
        }

        /// <summary>Whether there are no dipoles.</summary>
        public bool AreAbsent { get; }

        /// <summary>The coefficients of the powers of the packing fraction for all pairs, in angstrom³.</summary>
        public Differentiable[] Pairs { get; } = new Differentiable[s_pairs.Count];

        /// <summary>The same for all triplets, in angstrom⁶.</summary>
        public Differentiable[] Triplets { get; } = new Differentiable[s_triplets.Count];

        /// <summary>The dipolar molecules that are present, with everything that depends on one of them alone.</summary>
        private static Polar[] DipolesOf(SegmentChains chains)
        {
            var dipoles = new List<Polar>();
            for (int i = 0; i < chains.Fractions.Length; i++)
            {
                PcSaftComponent component = chains.Components[i];
                if (component.IsDipolar && chains.Contains(i))
                {
                    double momentPerSegment = ConversionOfSquaredMoment * component.DipoleMoment * component.DipoleMoment
                        / component.SegmentNumber;

                    // (u/T) sigma³ mu*², in which the energy and the volume cancel.
                    Differentiable strength = momentPerSegment / chains.Temperature;
                    dipoles.Add(new Polar(
                        i, component.SegmentNumber, chains.Fractions[i] * component.DipoleNumber * strength));
                }
            }

            return [.. dipoles];
        }

        /// <summary>Two dipoles (equations 8 and 10).</summary>
        private void AddPair(SegmentChains chains, Polar a, Polar b)
        {
            double m = Math.Min(Math.Sqrt(a.SegmentNumber * b.SegmentNumber), LargestSegmentNumber);
            Differentiable reducedEnergy = chains.DispersionEnergyBetween(a.Index, b.Index) / chains.Temperature;
            Differentiable weight = a.Strength * b.Strength / Cube(chains.SegmentDiameterBetween(a.Index, b.Index));
            Differentiable[] series = s_pairs.CoefficientsFor(m);
            Differentiable[] withEnergy = s_pairsWithEnergy.CoefficientsFor(m);
            for (int n = 0; n < series.Length; n++)
            {
                Pairs[n] += weight * (series[n] + withEnergy[n] * reducedEnergy);
            }
        }

        /// <summary>Three dipoles (equations 9 and 11).</summary>
        private void AddTriplet(SegmentChains chains, Polar a, Polar b, Polar c)
        {
            double m = Math.Min(Math.Cbrt(a.SegmentNumber * b.SegmentNumber * c.SegmentNumber), LargestSegmentNumber);
            Differentiable distances = chains.SegmentDiameterBetween(a.Index, b.Index)
                * chains.SegmentDiameterBetween(a.Index, c.Index)
                * chains.SegmentDiameterBetween(b.Index, c.Index);
            Differentiable weight = a.Strength * b.Strength * c.Strength / distances;
            Differentiable[] series = s_triplets.CoefficientsFor(m);
            for (int n = 0; n < series.Length; n++)
            {
                Triplets[n] += weight * series[n];
            }
        }
    }

    /// <summary>A dipolar substance of the mixture.</summary>
    /// <param name="Index">Its index in the mixture.</param>
    /// <param name="SegmentNumber">m.</param>
    /// <param name="Strength">x n (u/T) sigma³ mu*², in angstrom³.</param>
    private readonly record struct Polar(int Index, double SegmentNumber, Differentiable Strength);
}
