using static CoolPropSharp.PcSaft.Differentiable;

namespace CoolPropSharp.PcSaft.Contributions;

/// <summary>
/// Repulsion: molecules are chains of hard spheres that cannot overlap. J. Gross and G. Sadowski, Ind. Eng. Chem. Res. 40
/// (2001) 1244, equations A.4 to A.9.
/// </summary>
/// <remarks>
/// The spheres are those of T. Boublik, J. Chem. Phys. 53 (1970) 471, and G. A. Mansoori et al., J. Chem. Phys. 54 (1971)
/// 1523. The chains are those of W. G. Chapman, G. Jackson and K. E. Gubbins, Mol. Phys. 65 (1988) 1057.
/// </remarks>
internal sealed class HardChain : IContribution
{
    /// <inheritdoc/>
    public Differentiable EnergyOf(SegmentMixture mixture)
    {
        SegmentChains chains = mixture.Chains;
        Differentiable energy = chains.MeanSegmentNumber * EnergyOfSpheres(mixture);
        for (int i = 0; i < chains.Fractions.Length; i++)
        {
            double bonds = chains.Components[i].SegmentNumber - 1;
            if (bonds != 0 && chains.Contains(i))
            {
                energy -= bonds * chains.Fractions[i] * LogOnePlus(mixture.ExcessContactValue(i, i));
            }
        }

        return energy;
    }

    /// <summary>The energy per sphere, before the spheres are connected.</summary>
    private static Differentiable EnergyOfSpheres(SegmentMixture mixture)
    {
        Differentiable zeta0 = mixture.NumberDensity * mixture.Chains.Moment(0);
        Differentiable zeta1 = mixture.NumberDensity * mixture.Chains.Moment(1);
        Differentiable zeta2 = mixture.Zeta2;
        Differentiable zeta3 = mixture.PackingFraction;
        Differentiable free = 1 - zeta3;

        // zeta2³ / zeta3². The gas over a cold substance can be so thin that these powers would be rounded to zero.
        Differentiable ratio = zeta2 * Square(zeta2 / zeta3);
        return (3 * zeta1 * zeta2 / free
            + ratio * zeta3 / Square(free)
            + (ratio - zeta0) * LogOnePlus(-zeta3)) / zeta0;
    }
}
