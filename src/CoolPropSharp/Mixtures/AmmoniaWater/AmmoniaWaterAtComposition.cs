using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.MultiFluid;

namespace CoolPropSharp.Mixtures.AmmoniaWater;

/// <summary>The <see cref="AmmoniaWaterEquation"/> for one composition.</summary>
internal sealed class AmmoniaWaterAtComposition : IMixtureAtComposition
{
    private readonly AmmoniaWaterEquation _equation;
    private readonly PreparedEnergy _residual;

    /// <summary>x, the mole fraction of ammonia.</summary>
    private readonly double _x;

    public AmmoniaWaterAtComposition(AmmoniaWaterEquation equation, Composition composition)
    {
        if (composition.Count != equation.Components.Length)
        {
            throw new ArgumentException(
                $"There are {composition.Count} mole fractions for ammonia and water.", nameof(composition));
        }

        _equation = equation;
        _x = composition[equation.IndexOfAmmonia];
        _residual = equation.ResidualParts.WeightedBy(
            [.. composition, .. equation.Departures.Select(part => part.Factor.At(_x))]);
        Composition = composition;

        ReducingState reducing = equation.ReducingStateAt(composition, CompositionOrder.None);
        Equation = new EquationOfState(
            MixtureOfIdealGases.Create(
                equation.PureEquations, composition, reducing.Temperature.Value, reducing.Density, equation.GasConstant),
            _residual,
            equation.GasConstant,
            composition.Average(i => equation.Components[i].MolarMass),
            reducing.Temperature.Value,
            reducing.Density);

        // Only the lowest temperature depends on the composition. The other limits are the same for both components.
        Limits = equation.PureEquations[0].Limits with { MinimumTemperature = TripleLine.TemperatureAt(_x) };
    }

    /// <inheritdoc/>
    public Composition Composition { get; }

    /// <inheritdoc/>
    public EquationOfState Equation { get; }

    /// <inheritdoc/>
    public MixtureLimits Limits { get; }

    /// <inheritdoc/>
    public double HighestDensity => _equation.HighestReducedDensity * Equation.ReducingDensity;

    /// <inheritdoc/>
    public double DensityBetweenGasAndLiquid => Equation.ReducingDensity;

    /// <inheritdoc/>
    public SpinodalStart SpinodalStart =>
        SpinodalStart.ForMultiFluid(_equation.Options.LowestReducedCriticalDensity);

    /// <inheritdoc/>
    public ReducingState ReducingStateWith(CompositionOrder order) => _equation.ReducingStateAt(Composition, order);

    /// <inheritdoc/>
    public MixtureResidual ResidualAt(double tau, double delta, CompositionOrder order)
    {
        EnergyAtTemperature energy = _residual.At(tau);
        HelmholtzDerivatives total = (order is CompositionOrder.None or CompositionOrder.Third
            ? energy.CompleteAt(delta)
            : energy.UsualAt(delta)).DividedByPowersOf(tau, delta);
        if (order == CompositionOrder.None)
        {
            return new MixtureResidual(total);
        }

        HelmholtzDerivatives[] parts = energy.PartsAt(delta);
        foreach (ref HelmholtzDerivatives part in parts.AsSpan())
        {
            part = part.DividedByPowersOf(tau, delta);
        }

        HelmholtzDerivatives[] first = parts[..2];
        ReadOnlySpan<HelmholtzDerivatives> departures = parts.AsSpan(2);
        int a = _equation.IndexOfAmmonia;
        first[a].Add(DerivativeOfDeparture(1, departures), 1);

        // The pure components contribute linearly, and the departure depends on the fraction of ammonia only.
        HelmholtzDerivatives[,]? second = null;
        if (order >= CompositionOrder.Second)
        {
            second = new HelmholtzDerivatives[2, 2];
            second[a, a] = DerivativeOfDeparture(2, departures);
        }

        HelmholtzDerivatives[,,]? third = null;
        if (order >= CompositionOrder.Third)
        {
            third = new HelmholtzDerivatives[2, 2, 2];
            third[a, a, a] = DerivativeOfDeparture(3, departures);
        }

        return new MixtureResidual(total, first, second, third);
    }

    /// <inheritdoc/>
    public double IdealGasShareOf(int component, double temperature, double density) => MixtureOfIdealGases.ShareOf(
        _equation.PureEquations[component], Composition[component], Equation.GasConstant, temperature, density);

    /// <summary>Always null: no formula gives the density.</summary>
    public ImmutableArray<double>? SolveForDensities(double temperature, double pressure) => null;

    /// <summary>The derivative of x·(1 - x^gamma)·(alphar_1 + x·alphar_2 + x²·alphar_3) by x.</summary>
    /// <param name="order">How many times it is differentiated.</param>
    /// <param name="departures">alphar_1, alphar_2 and alphar_3.</param>
    private HelmholtzDerivatives DerivativeOfDeparture(int order, ReadOnlySpan<HelmholtzDerivatives> departures)
    {
        var sum = new HelmholtzDerivatives();
        for (int i = 0; i < departures.Length; i++)
        {
            sum.Add(departures[i], _equation.Departures[i].Factor.Derivative(order, _x));
        }

        return sum;
    }
}
