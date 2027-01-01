namespace CoolPropSharp.PcSaft;

/// <summary>The chains of <see cref="SegmentChains"/> at one density.</summary>
/// <param name="chains">The molecules at one temperature and composition.</param>
/// <param name="numberDensity">Molecules of all substances per cubic angstrom.</param>
internal sealed class SegmentMixture(SegmentChains chains, Differentiable numberDensity)
{
    /// <summary>Everything that does not depend on density.</summary>
    public SegmentChains Chains => chains;

    /// <summary>rho: all molecules per cubic angstrom.</summary>
    public Differentiable NumberDensity { get; } = numberDensity;

    /// <summary>zeta_2 (equation A.8).</summary>
    public Differentiable Zeta2 { get; } = numberDensity * chains.Moment(2);

    /// <summary>
    /// eta = zeta_3: the part of the volume that is filled by segments. No arrangement of spheres exceeds 0.74.
    /// </summary>
    public Differentiable PackingFraction { get; } = numberDensity * chains.Moment(3);

    /// <summary>
    /// g_ij - 1, where g_ij is the density of segments at the surface of another one, relative to the average (equation
    /// A.7). The 1 is left out because in a dilute gas only the rest matters.
    /// </summary>
    public Differentiable ExcessContactValue(int i, int j)
    {
        Differentiable free = 1 - PackingFraction;
        Differentiable reach = chains.HardDiameters[i] * chains.HardDiameters[j]
            / (chains.HardDiameters[i] + chains.HardDiameters[j]);
        Differentiable crowding = reach * Zeta2 / free;
        return (PackingFraction + 3 * crowding + 2 * crowding * crowding) / free;
    }
}
