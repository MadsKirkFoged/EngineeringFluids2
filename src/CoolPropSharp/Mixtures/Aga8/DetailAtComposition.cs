using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.MultiFluid;

namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>The <see cref="DetailEquation"/> for one composition.</summary>
internal sealed class DetailAtComposition : IMixtureAtComposition
{
    /// <summary>
    /// The equation is used up to this multiple of the reducing density. At 195 K and 140 MPa, the
    /// coldest gas at the highest pressure of the range, methane has 2.7 times this density.
    /// </summary>
    private const double HighestReducedDensity = 4;

    /// <summary>K³ is in L/mol.</summary>
    private const double CubicMetresPerLitre = 1e-3;

    private readonly DetailEquation _equation;
    private readonly DetailParameters _parameters;
    private readonly PreparedEnergy _residual;

    public DetailAtComposition(DetailEquation equation, Composition composition)
    {
        if (composition.Count != equation.Components.Length)
        {
            throw new ArgumentException(
                $"There are {composition.Count} mole fractions for {equation.Components.Length} components.",
                nameof(composition));
        }

        _equation = equation;
        _parameters = equation.Mixing.At(composition.AsSpan());
        _residual = equation.ResidualParts.WeightedBy(DetailWeights.Of(equation.Tables.Terms, _parameters));
        Composition = composition;

        double reducingDensity = 1 / (_parameters.Volume * CubicMetresPerLitre);
        Equation = new EquationOfState(
            MixtureOfIdealGases.Create(
                equation.PureEquations, composition, _parameters.Energy, reducingDensity, equation.GasConstant),
            _residual,
            equation.GasConstant,
            composition.Average(i => equation.Components[i].MolarMass),
            _parameters.Energy,
            reducingDensity);
    }

    /// <inheritdoc/>
    public Composition Composition { get; }

    /// <inheritdoc/>
    public EquationOfState Equation { get; }

    /// <inheritdoc/>
    public MixtureLimits Limits => Aga8Ranges.Published.Limits;

    /// <inheritdoc/>
    public double HighestDensity => HighestReducedDensity * Equation.ReducingDensity;

    /// <inheritdoc/>
    public double DensityBetweenGasAndLiquid => Equation.ReducingDensity;

    /// <inheritdoc/>
    /// <exception cref="PropertyNotAvailableException">Always: the equation is only for the gas.</exception>
    public SpinodalStart SpinodalStart => throw OnlyForGas("critical points");

    /// <inheritdoc/>
    public ReducingState ReducingStateWith(CompositionOrder order)
    {
        ThrowIfTooHigh(order);
        double volume = _parameters.Volume * CubicMetresPerLitre;
        if (order == CompositionOrder.None)
        {
            return new ReducingState(new CompositionFunction(_parameters.Energy), new CompositionFunction(volume));
        }

        DetailParameters[] slopes = Slopes();
        return new ReducingState(
            new CompositionFunction(_parameters.Energy, [.. slopes.Select(slope => slope.Energy)]),
            new CompositionFunction(volume, [.. slopes.Select(slope => slope.Volume * CubicMetresPerLitre)]));
    }

    /// <inheritdoc/>
    public MixtureResidual ResidualAt(double tau, double delta, CompositionOrder order)
    {
        ThrowIfTooHigh(order);
        EnergyAtTemperature energy = _residual.At(tau);
        HelmholtzDerivatives total = energy.CompleteAt(delta).DividedByPowersOf(tau, delta);
        if (order == CompositionOrder.None)
        {
            return new MixtureResidual(total);
        }

        // Only the weights of the terms depend on the composition.
        HelmholtzDerivatives[] terms = energy.PartsAt(delta);
        return new MixtureResidual(total, [.. Slopes().Select(slope =>
            SumOf(terms, DetailWeights.DerivativesOf(_equation.Tables.Terms, _parameters, slope))
                .DividedByPowersOf(tau, delta))]);
    }

    /// <inheritdoc/>
    public double IdealGasShareOf(int component, double temperature, double density) => MixtureOfIdealGases.ShareOf(
        _equation.PureEquations[component], Composition[component], Equation.GasConstant, temperature, density);

    /// <summary>Always null: no formula gives the density.</summary>
    public ImmutableArray<double>? SolveForDensities(double temperature, double pressure) => null;

    private static HelmholtzDerivatives SumOf(HelmholtzDerivatives[] terms, double[] weights)
    {
        var sum = new HelmholtzDerivatives();
        for (int i = 0; i < terms.Length; i++)
        {
            sum.Add(terms[i], weights[i]);
        }

        return sum;
    }

    private DetailParameters[] Slopes() =>
        [.. Enumerable.Range(0, Composition.Count).Select(i => _equation.Mixing.DerivativesAt(Composition.AsSpan(), i))];

    /// <summary>Only searches for phase equilibria and critical points need more than the first derivatives.</summary>
    private static void ThrowIfTooHigh(CompositionOrder order)
    {
        if (order > CompositionOrder.First)
        {
            throw OnlyForGas("phase equilibria");
        }
    }

    private static PropertyNotAvailableException OnlyForGas(string wanted) =>
        new($"The DETAIL equation of AGA 8 is only for gases and gives no {wanted}. Use GERG-2008.");
}
