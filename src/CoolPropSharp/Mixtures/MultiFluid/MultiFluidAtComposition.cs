using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.MultiFluid;

/// <summary>A <see cref="MultiFluidEquation"/> for one composition.</summary>
internal sealed class MultiFluidAtComposition : IMixtureAtComposition
{
    private readonly MultiFluidEquation _equation;
    private readonly ImmutableArray<MultiFluidComponent> _components;
    private readonly PreparedEnergy _residual;

    public MultiFluidAtComposition(MultiFluidEquation equation, Composition composition)
    {
        if (composition.Count != equation.Components.Length)
        {
            throw new ArgumentException(
                $"There are {composition.Count} mole fractions for {equation.Components.Length} components.",
                nameof(composition));
        }

        _equation = equation;
        _components = equation.PureEquations;
        _residual = equation.ResidualParts.WeightedBy(
        [
            .. composition,
            .. equation.Departures.Select(pair => composition[pair.First] * composition[pair.Second]),
        ]);
        Composition = composition;

        double reducingTemperature = equation.ReducingTemperature.ValueAt(composition.AsSpan());
        double reducingDensity = 1 / equation.ReducingVolume.ValueAt(composition.AsSpan());
        double gasConstant = equation.Options.UseUniversalGasConstant
            ? equation.Options.UniversalGasConstant
            : composition.Average(i => _components[i].GasConstant);
        Equation = new EquationOfState(
            MixtureOfIdealGases.Create(_components, composition, reducingTemperature, reducingDensity, gasConstant),
            _residual,
            gasConstant,
            composition.Average(i => _components[i].Description.MolarMass),
            reducingTemperature,
            reducingDensity);
    }

    /// <inheritdoc/>
    public Composition Composition { get; }

    /// <inheritdoc/>
    public EquationOfState Equation { get; }

    /// <inheritdoc/>
    public MixtureLimits Limits => new(
        Composition.Average(i => _components[i].Limits.MinimumTemperature),
        Composition.Average(i => _components[i].Limits.MaximumTemperature),
        Composition.Average(i => _components[i].Limits.MinimumPressure),
        Composition.Average(i => _components[i].Limits.MaximumPressure),
        _components[0].Limits.IsTemperatureEnforced);

    /// <inheritdoc/>
    public double HighestDensity => _equation.HighestReducedDensity * Equation.ReducingDensity;

    /// <inheritdoc/>
    public double DensityBetweenGasAndLiquid => Equation.ReducingDensity;

    /// <inheritdoc/>
    public SpinodalStart SpinodalStart =>
        SpinodalStart.ForMultiFluid(_equation.Options.LowestReducedCriticalDensity);

    /// <inheritdoc/>
    public ReducingState ReducingStateWith(CompositionOrder order) => new(
        _equation.ReducingTemperature.At(Composition.AsSpan(), order),
        _equation.ReducingVolume.At(Composition.AsSpan(), order));

    /// <inheritdoc/>
    public MixtureResidual ResidualAt(double tau, double delta, CompositionOrder order)
    {
        EnergyAtTemperature energy = _residual.At(tau);
        if (order == CompositionOrder.None)
        {
            return new MixtureResidual(energy.CompleteAt(delta).DividedByPowersOf(tau, delta));
        }

        // The sums over components and pairs are linear or bilinear in the mole fractions, so all derivatives are sums of
        // the same functions. There is no third one.
        int count = Composition.Count;
        HelmholtzDerivatives[] parts = energy.PartsAt(delta);
        var first = new HelmholtzDerivatives[count];
        var second = new HelmholtzDerivatives[count, count];
        var total = new HelmholtzDerivatives();
        for (int i = 0; i < count; i++)
        {
            first[i] = parts[i].DividedByPowersOf(tau, delta);
            total.Add(first[i], Composition[i]);
        }

        for (int pair = 0; pair < _equation.Departures.Length; pair++)
        {
            (int i, int j, _) = _equation.Departures[pair];
            HelmholtzDerivatives departure = parts[count + pair].DividedByPowersOf(tau, delta);
            total.Add(departure, Composition[i] * Composition[j]);
            first[i].Add(departure, Composition[j]);
            first[j].Add(departure, Composition[i]);
            second[i, j] = second[j, i] = departure;
        }

        return new MixtureResidual(
            order >= CompositionOrder.Third ? energy.CompleteAt(delta).DividedByPowersOf(tau, delta) : total, first, second);
    }

    /// <inheritdoc/>
    public double IdealGasShareOf(int component, double temperature, double density) => MixtureOfIdealGases.ShareOf(
        _components[component], Composition[component], Equation.GasConstant, temperature, density);

    /// <summary>Always null: no formula gives the density.</summary>
    public ImmutableArray<double>? SolveForDensities(double temperature, double pressure) => null;
}
