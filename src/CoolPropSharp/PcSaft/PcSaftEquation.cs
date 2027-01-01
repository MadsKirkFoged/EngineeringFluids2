using CoolPropSharp.PcSaft.Contributions;

namespace CoolPropSharp.PcSaft;

/// <summary>
/// The equation of state PC-SAFT for certain substances: the residual Helmholtz energy as the sum of several
/// contributions, for any temperature, density and composition.
/// </summary>
/// <remarks>
/// All derivatives are exact, see <see cref="Differentiable"/>. An equation never changes and can be shared between
/// threads.
/// </remarks>
internal sealed class PcSaftEquation
{
    /// <summary>The lowest temperature divided by the energy u/k of the strongest attraction.</summary>
    private const double LowestRatioToEnergy = 0.1;

    private readonly PcSaftComponent[] _components;
    private readonly PcSaftInteraction[,] _interactions;
    private readonly IContribution[] _contributions;

    /// <param name="components">The substances.</param>
    /// <param name="interactions">The interaction of each pair. Entries of a substance with itself are not used.</param>
    public PcSaftEquation(PcSaftComponent[] components, PcSaftInteraction[,] interactions)
    {
        _components = components;
        _interactions = interactions;
        _contributions = ContributionsFor(components);
    }

    public ReadOnlySpan<PcSaftComponent> Components => _components;

    public bool HasIons => _components.Any(component => component.IsIon);

    public bool HasWater => _components.Any(component => component.IsWater);

    /// <summary>
    /// The lowest and the highest temperature in K. For water, they are the limits of its correlations. Other
    /// substances have only a lower limit: it is far below their freezing points, and still colder the exponentials
    /// become too large.
    /// </summary>
    public (double Lowest, double Highest) TemperatureRange =>
        !HasWater ? (LowestRatioToEnergy * _components.Max(component => component.DispersionEnergy), double.PositiveInfinity)
        : !HasIons ? (WaterSegment.LowestTemperature, WaterSegment.HighestTemperature)
        : (WaterSegment.LowestTemperature, WaterPermittivity.HighestTemperature);

    /// <summary>
    /// The equation at one temperature and composition. It holds everything that does not depend on density, so it is worth
    /// keeping when several densities are needed.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="fractions">Mole fractions.</param>
    public SegmentChains ChainsAt(double temperature, ReadOnlySpan<double> fractions) =>
        CreateChains(temperature, ToDifferentiable(fractions));

    /// <summary>Returns the density in mol/m³ at which the segments fill a part of the volume.</summary>
    /// <param name="packingFraction">The filled part, from 0 to 0.74.</param>
    /// <param name="chains">The molecules at a temperature and composition.</param>
    public static double DensityAtPacking(double packingFraction, SegmentChains chains) =>
        packingFraction / AtDensity(chains, 1).PackingFraction.Value;

    /// <summary>
    /// Returns the residual Helmholtz energy a = A_res/(n R T) with its derivatives with respect to temperature at
    /// constant density.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="fractions">Mole fractions.</param>
    public Differentiable EnergyWithTemperature(double temperature, double density, ReadOnlySpan<double> fractions) =>
        EnergyOf(CreateMixture(Differentiable.Variable(temperature), density, ToDifferentiable(fractions)));

    /// <summary>The same with derivatives with respect to density in mol/m³ at constant temperature.</summary>
    /// <param name="chains">The molecules at a temperature and composition, see <see cref="ChainsAt"/>.</param>
    /// <param name="density">In mol/m³.</param>
    public Differentiable EnergyWithDensity(SegmentChains chains, double density) =>
        EnergyOf(AtDensity(chains, Differentiable.Variable(density)));

    /// <summary>
    /// Returns A_res/(n R T) with its derivatives with respect to the amount of one component, which is added at
    /// constant temperature and volume. The unit of the amount is the present amount n of all components together, and
    /// the first and second derivatives are those of A_res/(R T) per n. The first is the residual chemical potential,
    /// divided by R T.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³, before anything is added.</param>
    /// <param name="fractions">Mole fractions, before anything is added.</param>
    /// <param name="component">Index of the component that is added.</param>
    public Differentiable EnergyWithAmount(
        double temperature, double density, ReadOnlySpan<double> fractions, int component)
    {
        Differentiable[] amounts = ToDifferentiable(fractions);
        amounts[component] = Differentiable.Variable(fractions[component]);
        Differentiable total = 0;
        foreach (Differentiable amount in amounts)
        {
            total += amount;
        }

        return total * EnergyOf(CreateMixture(temperature, density, amounts));
    }

    /// <summary>The sum of all contributions, per molecule and divided by k T.</summary>
    public Differentiable EnergyOf(SegmentMixture mixture)
    {
        Differentiable sum = 0;
        foreach (IContribution contribution in _contributions)
        {
            sum += contribution.EnergyOf(mixture);
        }

        return sum;
    }

    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³. With the amounts it gives the partial density of each component.</param>
    /// <param name="amounts">The amounts of the components in this volume.</param>
    public SegmentMixture CreateMixture(
        Differentiable temperature, Differentiable density, ReadOnlySpan<Differentiable> amounts) =>
        AtDensity(CreateChains(temperature, amounts), density);

    private static SegmentMixture AtDensity(SegmentChains chains, Differentiable density) =>
        new(chains, PhysicalConstants.MoleculesPerCubicAngstrom * density * chains.Amount);

    private SegmentChains CreateChains(Differentiable temperature, ReadOnlySpan<Differentiable> amounts) =>
        new(_components, _interactions, temperature, amounts);

    /// <summary>All molecules are chains that attract each other. The other effects need certain substances.</summary>
    private static IContribution[] ContributionsFor(PcSaftComponent[] components)
    {
        List<IContribution> contributions = [new HardChain(), new Dispersion()];
        if (components.Any(component => component.IsDipolar))
        {
            contributions.Add(new Dipole());
        }

        if (components.Any(component => component.Association is not null))
        {
            contributions.Add(new Association());
        }

        if (components.Any(component => component.IsIon))
        {
            contributions.Add(new IonicAtmosphere());
        }

        return [.. contributions];
    }

    private static Differentiable[] ToDifferentiable(ReadOnlySpan<double> numbers)
    {
        var result = new Differentiable[numbers.Length];
        for (int i = 0; i < numbers.Length; i++)
        {
            result[i] = numbers[i];
        }

        return result;
    }
}
