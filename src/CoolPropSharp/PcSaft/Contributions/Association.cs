using static CoolPropSharp.PcSaft.Differentiable;

namespace CoolPropSharp.PcSaft.Contributions;

/// <summary>
/// Association: hydrogen bonds between certain sites of the molecules. J. Gross and G. Sadowski, Ind. Eng. Chem. Res. 41
/// (2002) 5510, after W. G. Chapman et al., Ind. Eng. Chem. Res. 29 (1990) 1709, and S. H. Huang and M. Radosz, Ind. Eng.
/// Chem. Res. 30 (1991) 1994.
/// </summary>
internal sealed class Association : IContribution
{
    /// <inheritdoc/>
    public Differentiable EnergyOf(SegmentMixture mixture)
    {
        Bonds bonds = mixture.Chains.Bonds;
        if (bonds.Sites.Length == 0)
        {
            return 0;
        }

        Differentiable[] free = UnbondedSites.Solve(MassActionConstants(mixture, bonds));
        Differentiable energy = 0;
        for (int a = 0; a < free.Length; a++)
        {
            Site site = bonds.Sites[a];
            energy += site.Count * mixture.Chains.Fractions[site.Component] * (Log(free[a]) - 0.5 * free[a] + 0.5);
        }

        return energy;
    }

    /// <summary>
    /// Returns n_B rho x_B Delta_AB for each site A (row) and each kind of site B (column), of which a molecule has n_B: how readily
    /// A finds a B to bond with.
    /// </summary>
    private static Differentiable[,] MassActionConstants(SegmentMixture mixture, Bonds bonds)
    {
        Site[] sites = bonds.Sites;
        var constants = new Differentiable[sites.Length, sites.Length];
        for (int a = 0; a < sites.Length; a++)
        {
            for (int b = 0; b < sites.Length; b++)
            {
                if (AssociationSites.CanBond(sites[a].Kind, sites[b].Kind))
                {
                    constants[a, b] = sites[b].Count * mixture.NumberDensity * mixture.Chains.Fractions[sites[b].Component]
                        * (1 + mixture.ExcessContactValue(sites[a].Component, sites[b].Component)) * bonds.Strengths[a, b];
                }
            }
        }

        return constants;
    }

    /// <summary>The part that does not depend on density.</summary>
    public sealed class Bonds
    {
        public Bonds(SegmentChains chains)
        {
            Sites = SitesOf(chains);
            Strengths = new Differentiable[Sites.Length, Sites.Length];
            for (int a = 0; a < Sites.Length; a++)
            {
                for (int b = 0; b < Sites.Length; b++)
                {
                    Strengths[a, b] = StrengthOf(chains, Sites[a], Sites[b]);
                }
            }
        }

        /// <summary>
        /// All places where a molecule can bond. Places of the same kind on the same molecule are equally often free, so they are one
        /// entry.
        /// </summary>
        public Site[] Sites { get; }

        /// <summary>Delta_AB in angstrom³ for each site A (row) and B (column), divided by the contact value g_AB.</summary>
        public Differentiable[,] Strengths { get; }

        private static Site[] SitesOf(SegmentChains chains)
        {
            var sites = new List<Site>();
            for (int i = 0; i < chains.Fractions.Length; i++)
            {
                if (chains.Components[i].Association is { } association && chains.Contains(i))
                {
                    sites.AddRange(association.Sites.CountBy(kind => kind).Select(
                        group => new Site(i, association, group.Key, group.Value)));
                }
            }

            return [.. sites];
        }

        /// <summary>
        /// Between two substances the rules of J. P. Wolbach and S. I. Sandler, Ind. Eng. Chem. Res. 37 (1998) 2917, apply: the
        /// average energy, and the geometric mean of the volumes with a correction for different sizes.
        /// </summary>
        private static Differentiable StrengthOf(SegmentChains chains, Site a, Site b)
        {
            double energy = 0.5 * (a.Bonds.Energy + b.Bonds.Energy);
            Differentiable product = chains.SegmentDiameters[a.Component] * chains.SegmentDiameters[b.Component];
            Differentiable meanVolume = product * Sqrt(product);
            double kappa = Math.Sqrt(a.Bonds.Volume * b.Bonds.Volume);

            // sigma_ij³ kappa_ij, in which sigma_ij³ cancels.
            return (Exp(energy / chains.Temperature) - 1) * kappa * meanVolume;
        }
    }

    /// <summary>A place where a molecule can bond.</summary>
    /// <param name="Component">Index of the substance of the molecule.</param>
    /// <param name="Bonds">The bonds of this substance.</param>
    /// <param name="Kind">The kind of the site.</param>
    /// <param name="Count">How many of these sites a molecule has.</param>
    public readonly record struct Site(int Component, PcSaftAssociation Bonds, AssociationSite Kind, int Count);
}
