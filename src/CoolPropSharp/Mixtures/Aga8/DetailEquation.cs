using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.Gerg;
using CoolPropSharp.Mixtures.MultiFluid;

namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>The DETAIL equation of AGA Report No. 8, Part 1, for some of its components.</summary>
/// <remarks>
/// <para>
/// The publication gives the residual Helmholtz energy as
/// <c>rho·B(T, x) - delta·sum_{13..18} C_n(x)·T^-u_n + sum_{13..58} C_n(x)·T^-u_n·delta^b_n·exp(-delta^k_n)</c>
/// with delta = K³·rho. B is a sum over 18 terms and over all pairs of components.
/// </para>
/// <para>
/// With tau = U/T, where U is the energy of the mixture, every term becomes a constant that depends on the composition, times
/// delta^b·tau^u·exp(-delta^k). So the equation needs no code of its own for its derivatives. The terms are the same for every
/// composition, and only their weights change, see <see cref="DetailWeights"/>.
/// </para>
/// </remarks>
internal sealed class DetailEquation : IMixtureEquation
{
    /// <summary>The unit of density in the publication, in mol/m³.</summary>
    private const double MolePerLitre = 1000;

    /// <param name="components">The components. None may occur twice, see <see cref="Aga8Tables.FindAll"/>.</param>
    /// <param name="tables">The published numbers.</param>
    public DetailEquation(ImmutableArray<DetailComponent> components, Aga8Tables tables)
    {
        Substances = components;
        Tables = tables;
        PureEquations = [.. components.Select(CreateIdealGas)];
        Components = [.. PureEquations.Select(component => component.Description)];
        Mixing = new DetailMixingRules(components, tables);
        ResidualParts = new SummandTable(DetailWeights.CreateTerms(tables.Terms));
    }

    /// <summary>The published numbers.</summary>
    public Aga8Tables Tables { get; }

    /// <summary>The published numbers of the components.</summary>
    public ImmutableArray<DetailComponent> Substances { get; }

    /// <inheritdoc/>
    public ImmutableArray<MixtureComponent> Components { get; }

    /// <summary>The components as ideal gases. Their residual parts are empty, because the equation has none for a component.</summary>
    public ImmutableArray<MultiFluidComponent> PureEquations { get; }

    /// <summary>How the parameters of the mixture follow from those of the components.</summary>
    public DetailMixingRules Mixing { get; }

    /// <summary>All terms, each as an energy of its own. A composition gives each of them a weight.</summary>
    public SummandTable ResidualParts { get; }

    /// <summary>R in J/(mol·K).</summary>
    public double GasConstant => Tables.GasConstant;

    /// <inheritdoc/>
    public IMixtureAtComposition At(Composition composition) => new DetailAtComposition(this, composition);

    /// <inheritdoc/>
    public IMixtureEquation Among(IReadOnlyList<int> components) =>
        new DetailEquation([.. components.Select(i => Substances[i])], Tables);

    /// <summary>
    /// alpha0 = ln(rho/rho0) + n1 + n2/T + (n3 - 1)·ln(1/T) + n4·ln sinh(theta4/T) - n5·ln cosh(theta5/T)
    /// + n6·ln sinh(theta6/T) - n7·ln cosh(theta7/T). Its variables are 1 K / T and rho in mol/L.
    /// </summary>
    private MultiFluidComponent CreateIdealGas(DetailComponent component)
    {
        const double UnitTemperature = 1;
        const double ReferencePressure = 101_325;
        const double ReferenceTemperature = 298.15;
        double referenceDensity = ReferencePressure / (GasConstant * ReferenceTemperature) / MolePerLitre;

        ImmutableArray<double> n = component.IdealGasCoefficients;
        CaloricShift shift = component.CaloricShift;
        HelmholtzEnergy idealGas = HelmholtzEnergyFactory.Create(
            [
                new LeadTermData(n[0] - Math.Log(referenceDensity), n[1]),
                new LogTauTermData(n[2] - 1),
                .. GergComponentReader.VibrationTerms(n, component.IdealGasTemperatures, UnitTemperature),
                new OffsetTermData(-shift.Entropy / GasConstant, shift.Enthalpy / (GasConstant * UnitTemperature), ReferenceState: ""),
            ],
            UnitTemperature);

        // The critical points are only needed for first guesses.
        FluidData sameFluid = GergTables.Of(GergEdition.Gerg2008).Find(component.Name);
        return new MultiFluidComponent
        {
            Description = MultiFluidComponent.Create(sameFluid).Description with
            {
                Name = component.Name,
                MolarMass = component.MolarMass,
                TripleTemperature = null,
                TriplePressure = null,
            },
            IdealGas = idealGas,
            Residual = new HelmholtzEnergy([]),
            GasConstant = GasConstant,
            ReducingTemperature = UnitTemperature,
            ReducingDensity = MolePerLitre,
            Limits = Aga8Ranges.Published.Limits,
        };
    }
}
