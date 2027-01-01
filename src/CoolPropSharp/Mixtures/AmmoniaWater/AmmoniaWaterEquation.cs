using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.IdealGas;
using CoolPropSharp.Mixtures.MultiFluid;

namespace CoolPropSharp.Mixtures.AmmoniaWater;

/// <summary>
/// The equation for mixtures of ammonia and water that IAPWS recommends:
/// <code>
/// alphar(tau, delta, x) = (1 - x)·alphar_water + x·alphar_ammonia
///     + x·(1 - x^gamma)·(alphar_1 + x·alphar_2 + x²·alphar_3)
/// T_n(x) = (1 - x)²·T_water + x²·T_ammonia + 2·x·(1 - x^alpha)·k_T·(T_water + T_ammonia)/2
/// V_n(x) = (1 - x)²·V_water + x²·V_ammonia + 2·x·(1 - x^beta)·k_V·(V_water + V_ammonia)/2
/// </code>
/// with tau = T_n / T, delta = rho·V_n and the mole fraction x of ammonia.
/// </summary>
/// <remarks>
/// R. Tillner-Roth and D. G. Friend, J. Phys. Chem. Ref. Data 27 (1998) 63, and IAPWS G4-01(2001). The equation was fitted
/// together with the ammonia equation of 1993, so it must not be combined with the newer one that describes pure ammonia
/// elsewhere here.
/// </remarks>
internal sealed class AmmoniaWaterEquation : IMixtureEquation
{
    private readonly AmmoniaWaterParameters _parameters;

    /// <param name="parameters">The published numbers.</param>
    /// <param name="indexOfAmmonia">0 if ammonia is the first component, 1 if it is the second.</param>
    /// <param name="options">Says where searches for critical points start.</param>
    public AmmoniaWaterEquation(AmmoniaWaterParameters parameters, int indexOfAmmonia, MixtureOptions options)
    {
        _parameters = parameters;
        IndexOfAmmonia = indexOfAmmonia;
        Options = options;
        PureEquations = indexOfAmmonia == 0
            ? [parameters.Ammonia, parameters.Water]
            : [parameters.Water, parameters.Ammonia];
        HighestReducedDensity = PureEquations.Min(component => component.HighestReducedDensity);
        Components = [.. PureEquations.Select(component => component.Description)];
        ResidualParts = new SummandTable(
            [.. PureEquations.Select(component => component.Residual), .. Departures.Select(part => part.Energy)]);
    }

    /// <inheritdoc/>
    public ImmutableArray<MixtureComponent> Components { get; }

    /// <summary>The equations of the pure components, in the same order.</summary>
    public ImmutableArray<MultiFluidComponent> PureEquations { get; }

    /// <summary>The highest reduced density up to which the equations of both components are used.</summary>
    public double HighestReducedDensity { get; }

    /// <summary>The position of ammonia among the components, 0 or 1.</summary>
    public int IndexOfAmmonia { get; }

    public MixtureOptions Options { get; }

    /// <summary>In J/(mol·K), the same for both components and their mixtures.</summary>
    public double GasConstant => _parameters.Water.GasConstant;

    /// <summary>alphar_1, alphar_2 and alphar_3, each with the function of the composition that multiplies it.</summary>
    public ImmutableArray<(MixingFunction Factor, HelmholtzEnergy Energy)> Departures => _parameters.Departures;

    /// <summary>The residual parts of the components, followed by those in <see cref="Departures"/>.</summary>
    public SummandTable ResidualParts { get; }

    /// <summary>Whether this equation describes a mixture of some fluids.</summary>
    /// <remarks>
    /// Another zero of enthalpy and entropy makes no difference. But a fluid whose equation was replaced, for example
    /// "Ammonia-SRK", is a wish for this other equation.
    /// </remarks>
    public static bool Describes(ImmutableArray<FluidData> fluids)
    {
        return fluids.Length == 2 && (IsPair(fluids[0], fluids[1]) || IsPair(fluids[1], fluids[0]));

        static bool IsPair(FluidData first, FluidData second) => IsShipped(first, "Ammonia") && IsShipped(second, "Water");

        static bool IsShipped(FluidData fluid, string name)
        {
            FluidData shipped = FluidLibrary.Shipped.Find(name);

            // The arrays are compared by reference. A fluid that was read from another file counts as replaced, even with the same
            // numbers. One with another reference state keeps the array.
            return fluid.Identity.CasNumber == shipped.Identity.CasNumber
                && fluid.EquationOfState.ResidualTerms == shipped.EquationOfState.ResidualTerms;
        }
    }

    /// <summary>Returns the published equation with the zeros of enthalpy and entropy that were chosen for two fluids.</summary>
    /// <param name="fluids">Two fluids that this equation <see cref="Describes"/>, in the wanted order.</param>
    /// <param name="options">Says where searches for critical points start.</param>
    public static AmmoniaWaterEquation Create(ImmutableArray<FluidData> fluids, MixtureOptions options)
    {
        int ammonia = fluids[0].Identity.CasNumber == FluidLibrary.Shipped.Find("Ammonia").Identity.CasNumber ? 0 : 1;
        AmmoniaWaterParameters published = AmmoniaWaterParameters.Published;
        return new AmmoniaWaterEquation(
            published with
            {
                Ammonia = Shift(published.Ammonia, fluids[ammonia].EquationOfState.CaloricShift),
                Water = Shift(published.Water, fluids[1 - ammonia].EquationOfState.CaloricShift),
            },
            ammonia,
            options);
    }

    /// <inheritdoc/>
    public IMixtureAtComposition At(Composition composition) => new AmmoniaWaterAtComposition(this, composition);

    /// <inheritdoc/>
    public IMixtureEquation Among(IReadOnlyList<int> components) => components is [var only]
        ? new MultiFluidEquation(
            [PureEquations[only]],
            InteractionMatrix.Create(1, (_, _) => throw new InvalidOperationException("One component is no pair.")),
            Options with { UseUniversalGasConstant = false })
        : this;

    /// <summary>T_n in K and V_n in m³/mol with their derivatives.</summary>
    public ReducingState ReducingStateAt(Composition composition, CompositionOrder order) => new(
        Mix(component => component.ReducingTemperature, _parameters.TemperatureFactor, _parameters.TemperatureFunction,
            composition, order),
        Mix(component => 1 / component.ReducingDensity, _parameters.VolumeFactor, _parameters.VolumeFunction,
            composition, order));

    /// <remarks>
    /// The fraction of water stands where the publication has 1 - x in a square. So the function depends on both fractions,
    /// as the convention of <see cref="IMixtureEquation"/> wants it.
    /// </remarks>
    private CompositionFunction Mix(
        Func<MultiFluidComponent, double> valueOf, double factor, MixingFunction function, Composition x, CompositionOrder order)
    {
        int a = IndexOfAmmonia;
        int w = 1 - a;
        double ammonia = valueOf(PureEquations[a]);
        double water = valueOf(PureEquations[w]);
        double OfPair(int derivative) => factor * (water + ammonia) * function.Derivative(derivative, x[a]);

        var first = new double[2];
        first[w] = 2 * x[w] * water;
        first[a] = 2 * x[a] * ammonia + OfPair(1);

        double[,]? second = null;
        if (order >= CompositionOrder.Second)
        {
            second = new double[2, 2];
            second[w, w] = 2 * water;
            second[a, a] = 2 * ammonia + OfPair(2);
        }

        double[,,]? third = null;
        if (order >= CompositionOrder.Third)
        {
            third = new double[2, 2, 2];
            third[a, a, a] = OfPair(3);
        }

        return new CompositionFunction(x[w] * x[w] * water + x[a] * x[a] * ammonia + OfPair(0), first, second, third);
    }

    /// <remarks>
    /// The publication sets the internal energy and the entropy of both liquids to zero at their triple points. The data files of the
    /// pure fluids do nearly the same, so their shift can be added.
    /// </remarks>
    private static MultiFluidComponent Shift(MultiFluidComponent component, CaloricShift shift) => shift == default
        ? component
        : component with
        {
            IdealGas = component.IdealGas.With(new OffsetTerm(
                -shift.Entropy / component.GasConstant,
                shift.Enthalpy / (component.GasConstant * component.ReducingTemperature))),
        };
}
