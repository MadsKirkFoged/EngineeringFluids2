using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.IdealGas;
using CoolPropSharp.Mixtures;

namespace CoolPropSharp.Cubics;

/// <summary>A cubic equation for one fluid or for a mixture of fixed composition.</summary>
internal sealed class CubicAtComposition : IMixtureAtComposition
{
    private readonly CubicMixtureEquation _equation;
    private readonly CubicResidual _residual;

    public CubicAtComposition(CubicMixtureEquation equation, Composition composition)
    {
        _equation = equation;
        Composition = composition;
        _residual = new CubicResidual(equation, composition);
        ThrowIfTranslatedTooFar();

        Equation = new EquationOfState(
            CreateIdealGas(),
            new HelmholtzEnergy([_residual]),
            equation.GasConstant,
            composition.Average(i => equation.Fluids[i].Fluid.MolarMass),
            CubicMixtureEquation.ReducingTemperature,
            CubicMixtureEquation.ReducingDensity);
        DensityBetweenGasAndLiquid = 1 / composition.Average(i => 1 / equation.Fluids[i].CriticalDensity);
    }

    /// <inheritdoc/>
    public Composition Composition { get; }

    /// <inheritdoc/>
    public EquationOfState Equation { get; }

    /// <inheritdoc/>
    public MixtureLimits Limits => _equation.Limits;

    /// <summary>b in m³/mol.</summary>
    public double Covolume => _residual.Covolume;

    /// <summary>c in m³/mol.</summary>
    public double Translation => _residual.Translation;

    /// <summary>
    /// The density 1/(b - c) in mol/m³ that the fluid would have under infinite pressure. The equation has no meaning beyond
    /// it.
    /// </summary>
    public double DensityOfClosePacking => 1 / (Covolume - Translation);

    /// <inheritdoc/>
    /// <remarks>The factor is that of the original. Cold liquids under high pressure can be denser.</remarks>
    public double HighestDensity => 0.9 * DensityOfClosePacking;

    /// <inheritdoc/>
    public double HighestPossibleDensity => 0.999 * DensityOfClosePacking;

    /// <inheritdoc/>
    /// <remarks>
    /// This is the average of the critical volumes. The original calls every state above 1 mol/m³ a liquid, because this is
    /// the reducing density of the equation. See 10-7.5 in docs/DIFFERENCES.md.
    /// </remarks>
    public double DensityBetweenGasAndLiquid { get; }

    /// <inheritdoc/>
    public SpinodalStart SpinodalStart => CreateSpinodalStart();

    /// <summary>a(T) in J·m³/mol².</summary>
    public double AttractionAt(double temperature) => AttractionAsFunctionOfTau(temperature).Value;

    /// <summary>a(T) in J·m³/mol² and da/dT.</summary>
    public (double Value, double Slope) AttractionWithSlopeAt(double temperature)
    {
        PowerSeries attraction = AttractionAsFunctionOfTau(temperature);
        double slopeOfTau = -CubicMixtureEquation.ReducingTemperature / (temperature * temperature);
        return (attraction.Value, attraction.Derivative(1) * slopeOfTau);
    }

    /// <summary>
    /// Returns the density in mol/m³ at which a uniform fluid has a certain internal energy, or null if there is none.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="energy">In J/mol.</param>
    /// <remarks>
    /// The residual internal energy is -(a - T·da/dT)·ln[(1 + first·rho)/(1 + second·rho)]/((Delta1 - Delta2)·b), which can be
    /// solved for rho.
    /// </remarks>
    /// <exception cref="OutOfRangeException">The internal energy does not depend on density at this temperature.</exception>
    public double? DensityWithInternalEnergy(double temperature, double energy)
    {
        const double Negligible = 1e-8;
        PowerSeries attraction = AttractionAsFunctionOfTau(temperature);
        double factor = attraction.Value + CubicMixtureEquation.ReducingTemperature / temperature * attraction.Derivative(1);
        double criticalTemperature = Limits.MaximumTemperature / CubicMixtureEquation.HighestReducedTemperature;
        if (Math.Abs(factor) <= Negligible * Math.Abs(AttractionAt(criticalTemperature)))
        {
            throw new OutOfRangeException(
                $"At {temperature} K, this equation gives the same internal energy for every density.");
        }

        CubicForm form = _equation.Form;
        const double AnyDensity = 1;
        double ofIdealGas = Equation.At(temperature, AnyDensity)[Property.IdealGasMolarInternalEnergy];
        double logarithm = (ofIdealGas - energy) / factor * (form.Delta1 - form.Delta2) * Covolume;
        double first = form.Delta1 * Covolume + Translation;
        double second = form.Delta2 * Covolume + Translation;
        double density = double.ExpM1(logarithm) / (first - Math.Exp(logarithm) * second);
        return density > 0 && density < DensityOfClosePacking ? density : null;
    }

    /// <inheritdoc/>
    public ReducingState ReducingStateWith(CompositionOrder order) => _equation.ReducingState;

    /// <inheritdoc/>
    public MixtureResidual ResidualAt(double tau, double delta, CompositionOrder order) =>
        _residual.At(tau, delta, order);

    /// <inheritdoc/>
    public double IdealGasShareOf(int component, double temperature, double density) =>
        _equation.Fluids[component].IdealGas.At(
            CubicMixtureEquation.ReducingTemperature / temperature, density / CubicMixtureEquation.ReducingDensity).Value
        + Math.Log(Composition[component]);

    /// <summary>
    /// Returns every density in mol/m³ that belongs to a temperature and a pressure, in ascending order. There are one or
    /// three. The middle one of three is unstable. Below zero pressure there can be none.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public ImmutableArray<double> DensitiesAt(double temperature, double pressure) => new CubicPressure(
        _equation.GasConstant * temperature, AttractionAt(temperature), Covolume, Translation, _equation.Form)
        .SolveForDensities(pressure);

    ImmutableArray<double>? IMixtureAtComposition.SolveForDensities(double temperature, double pressure) =>
        DensitiesAt(temperature, pressure);

    private PowerSeries AttractionAsFunctionOfTau(double temperature) => _equation.MixingRule.AttractionAt(
        CubicMixtureEquation.ReducingTemperature / temperature, Composition.AsSpan(), CompositionOrder.None).Value;

    /// <summary>The ideal gases side by side, and the entropy that is gained when they mix.</summary>
    private HelmholtzEnergy CreateIdealGas()
    {
        var terms = ImmutableArray.CreateBuilder<IHelmholtzTerm>();
        double mixing = 0;
        for (int i = 0; i < Composition.Count; i++)
        {
            double fraction = Composition[i];
            if (fraction > 0)
            {
                terms.Add(new HelmholtzEnergy(_equation.Fluids[i].IdealGas.Terms, prefactor: fraction));
                mixing += fraction * Math.Log(fraction);
            }
        }

        terms.Add(new OffsetTerm(mixing, 0));
        return new HelmholtzEnergy(terms.ToImmutable());
    }

    /// <summary>
    /// The values for multi-fluid equations, multiplied by a typical critical point. The search ends a little below the density
    /// of close packing, where the pressure becomes infinite.
    /// </summary>
    private SpinodalStart CreateSpinodalStart()
    {
        const double HighestShareOfClosePacking = 1 / 1.1;
        double tau = CubicMixtureEquation.ReducingTemperature
            / Composition.Average(i => _equation.Fluids[i].Fluid.CriticalTemperature);
        double delta = DensityFromCorrelation() / CubicMixtureEquation.ReducingDensity;
        SpinodalStart reduced = SpinodalStart.ForMultiFluid(_equation.LowestReducedCriticalDensity);
        return new SpinodalStart(
            Tau: reduced.Tau * tau,
            Delta: reduced.Delta * delta,
            HighestDelta: HighestShareOfClosePacking * DensityOfClosePacking / CubicMixtureEquation.ReducingDensity,
            HighestTau: reduced.HighestTau * tau);
    }

    /// <summary>
    /// A typical critical density in mol/m³. The original gets it from this correlation, and the start of the search decides
    /// which critical points are found.
    /// </summary>
    private double DensityFromCorrelation() => 1 / Composition.Average(i =>
    {
        const double Slope = 2.14107171795; // In J/(mol·K).
        const double Volume = 0.00773144012514e-3; // In m³/mol.
        CubicFluid fluid = _equation.Fluids[i].Fluid;
        return Slope * fluid.CriticalTemperature / fluid.CriticalPressure + Volume - fluid.VolumeTranslation;
    });

    private void ThrowIfTranslatedTooFar()
    {
        if (!(Covolume > Translation))
        {
            throw new ArgumentException(
                InvariantText.Of($"The volume translation of {Translation} m³/mol must be smaller than the covolume of "
                    + $"{Covolume} m³/mol. Otherwise there is no liquid."));
        }
    }
}
