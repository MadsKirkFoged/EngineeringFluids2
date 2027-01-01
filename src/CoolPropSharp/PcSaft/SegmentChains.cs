using CoolPropSharp.PcSaft.Contributions;

namespace CoolPropSharp.PcSaft;

/// <summary>
/// The molecules at one temperature and composition, seen as chains of spheres: everything that several contributions to the
/// energy have in common and that does not depend on density.
/// </summary>
/// <remarks>
/// <para>
/// A search for a density needs the energy at many densities of the same temperature and composition. This part is calculated
/// only once then, and <see cref="SegmentMixture"/> adds the density.
/// </para>
/// <para>
/// Symbols and equations are those of J. Gross and G. Sadowski, Ind. Eng. Chem. Res. 40 (2001) 1244. Lengths are in
/// angstrom, energies are divided by the Boltzmann constant and in K.
/// </para>
/// </remarks>
internal sealed class SegmentChains
{
    private const double IonDiameterFactor = 0.88;

    private readonly PcSaftComponent[] _components;
    private readonly PcSaftInteraction[,] _interactions;
    private readonly Differentiable[] _moments;

    // What single contributions need. Several threads may calculate the same object at the same time, which does no harm.
    private Dispersion.Attraction? _attraction;
    private Dipole.Interactions? _dipoles;
    private Association.Bonds? _bonds;

    /// <param name="components">The substances.</param>
    /// <param name="interactions">The interaction of each pair. Entries of a substance with itself are not used.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="amounts">The amounts of the substances, relative to each other.</param>
    public SegmentChains(
        PcSaftComponent[] components,
        PcSaftInteraction[,] interactions,
        Differentiable temperature,
        ReadOnlySpan<Differentiable> amounts)
    {
        _components = components;
        _interactions = interactions;
        Temperature = temperature;

        foreach (Differentiable amount in amounts)
        {
            Amount += amount;
        }

        int count = components.Length;
        Fractions = new Differentiable[count];
        SegmentDiameters = new Differentiable[count];
        HardDiameters = new Differentiable[count];
        for (int i = 0; i < count; i++)
        {
            Fractions[i] = amounts[i] / Amount;
            MeanSegmentNumber += components[i].SegmentNumber * Fractions[i];
            SegmentDiameters[i] = components[i].IsWater
                ? WaterSegment.DiameterAt(temperature)
                : components[i].SegmentDiameter;
            HardDiameters[i] = HardDiameterOf(i);
        }

        _moments = [MomentOf(0), MomentOf(1), MomentOf(2), MomentOf(3)];
    }

    public ReadOnlySpan<PcSaftComponent> Components => _components;

    /// <summary>T in K.</summary>
    public Differentiable Temperature { get; }

    /// <summary>The sum of the amounts, in their unit.</summary>
    public Differentiable Amount { get; }

    /// <summary>x_i: the mole fractions.</summary>
    public Differentiable[] Fractions { get; }

    /// <summary>sigma_i: the diameter of a segment, up to which others can approach without force.</summary>
    public Differentiable[] SegmentDiameters { get; }

    /// <summary>
    /// d_i: the diameter of a hard sphere that stands for the soft segment (equation A.9). It shrinks with temperature,
    /// because faster molecules come closer. For ions it is constant: C. Held et al., Chem. Eng. Res. Des. 92 (2014)
    /// 2884.
    /// </summary>
    public Differentiable[] HardDiameters { get; }

    /// <summary>m: the average number of segments of a molecule (equation A.5).</summary>
    public Differentiable MeanSegmentNumber { get; }

    /// <summary>What the dispersion needs.</summary>
    public Dispersion.Attraction Attraction => _attraction ??= new Dispersion.Attraction(this);

    /// <summary>What the dipoles need.</summary>
    public Dipole.Interactions Dipoles => _dipoles ??= new Dipole.Interactions(this);

    /// <summary>What the hydrogen bonds need.</summary>
    public Association.Bonds Bonds => _bonds ??= new Association.Bonds(this);

    /// <summary>zeta_n / rho = (pi/6) sum x_i m_i d_i^n (equation A.8), for n from 0 to 3.</summary>
    public Differentiable Moment(int n) => _moments[n];

    /// <summary>Whether a mixture contains a substance, or the derivative with respect to its amount is wanted.</summary>
    public bool Contains(int component) => Fractions[component] is not { Value: 0, First: 0, Second: 0 };

    /// <summary>sigma_ij: the average diameter of two segments (equation A.14).</summary>
    public Differentiable SegmentDiameterBetween(int i, int j) => 0.5 * (SegmentDiameters[i] + SegmentDiameters[j]);

    /// <summary>
    /// u_ij: the depth of the attraction between two segments (equation A.15). Ions with charges of the same sign do not
    /// attract each other, not even two of the same kind: L. F. Cameretti et al., Ind. Eng. Chem. Res. 44 (2005) 3355.
    /// </summary>
    public Differentiable DispersionEnergyBetween(int i, int j)
    {
        if (_components[i].Charge * _components[j].Charge > 0)
        {
            return 0;
        }

        double average = Math.Sqrt(_components[i].DispersionEnergy * _components[j].DispersionEnergy);
        return i == j
            ? average
            : average * (1 - _interactions[i, j].Kij - _interactions[i, j].KijPerKelvin * Temperature);
    }

    private Differentiable HardDiameterOf(int i) => _components[i].IsIon
        ? IonDiameterFactor * SegmentDiameters[i]
        : SegmentDiameters[i] * (1 - 0.12 * Differentiable.Exp(-3 * _components[i].DispersionEnergy / Temperature));

    private Differentiable MomentOf(int n)
    {
        Differentiable sum = 0;
        for (int i = 0; i < _components.Length; i++)
        {
            Differentiable term = _components[i].SegmentNumber * Fractions[i];
            for (int power = 0; power < n; power++)
            {
                term *= HardDiameters[i];
            }

            sum += term;
        }

        return Math.PI / 6 * sum;
    }
}
