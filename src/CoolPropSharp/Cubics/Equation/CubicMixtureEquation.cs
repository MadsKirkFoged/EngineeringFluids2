using System.Collections.Immutable;
using CoolPropSharp.Mixtures;

namespace CoolPropSharp.Cubics;

/// <summary>A cubic equation of state for certain fluids and their mixtures with any composition.</summary>
/// <remarks>
/// The reducing temperature is 1 K and the reducing density 1 mol/m³ for every mixture. So tau is 1 K / T, and delta is the
/// density.
/// </remarks>
internal sealed class CubicMixtureEquation : IMixtureEquation
{
    /// <summary>In K.</summary>
    public const double ReducingTemperature = 1;

    /// <summary>In mol/m³.</summary>
    public const double ReducingDensity = 1;

    /// <summary>The equation is used up to this multiple of the highest critical temperature, as in the original.</summary>
    public const double HighestReducedTemperature = 10;

    private readonly MixtureOptions _options;

    /// <param name="form">The cubic equation.</param>
    /// <param name="fluids">The components.</param>
    /// <param name="mixingRule">
    /// The mixing rule. It must belong to <paramref name="fluids"/> in the same order.
    /// </param>
    /// <param name="options">Settings, among them the gas constant.</param>
    public CubicMixtureEquation(
        CubicForm form, ImmutableArray<CubicComponent> fluids, IMixingRule mixingRule, MixtureOptions options)
    {
        Form = form;
        Fluids = fluids;
        MixingRule = mixingRule;
        _options = options;
        Components = [.. fluids.Select(fluid => fluid.ToMixtureComponent())];
        Limits = CreateLimits(fluids);
        ReducingState = ReducingState.Constant(ReducingTemperature, ReducingDensity, fluids.Length);
    }

    public CubicForm Form { get; }

    /// <summary>The components with their constants in this equation.</summary>
    public ImmutableArray<CubicComponent> Fluids { get; }

    /// <inheritdoc/>
    public ImmutableArray<MixtureComponent> Components { get; }

    public IMixingRule MixingRule { get; }

    /// <summary>The range of the equation. It is the same for every composition.</summary>
    public MixtureLimits Limits { get; }

    /// <summary>The reducing temperature and density, with the derivatives by mole fractions, which are zero.</summary>
    public ReducingState ReducingState { get; }

    /// <summary>In J/(mol·K). The same for all components.</summary>
    public double GasConstant => _options.UniversalGasConstant;

    /// <summary>Where the search for critical points starts, as a fraction of the typical critical density.</summary>
    public double LowestReducedCriticalDensity => _options.LowestReducedCriticalDensity;

    /// <inheritdoc cref="IMixtureEquation.At"/>
    public CubicAtComposition At(Composition composition) => composition.Count == Fluids.Length
        ? new CubicAtComposition(this, composition)
        : throw new ArgumentException(
            $"There are {composition.Count} mole fractions for {Fluids.Length} components.", nameof(composition));

    IMixtureAtComposition IMixtureEquation.At(Composition composition) => At(composition);

    /// <summary>The same equation with another mixing rule for the same components.</summary>
    public CubicMixtureEquation With(IMixingRule mixingRule) => new(Form, Fluids, mixingRule, _options);

    /// <summary>The same equation with one component replaced.</summary>
    public CubicMixtureEquation With(int component, CubicFluid fluid)
    {
        ImmutableArray<CubicComponent> fluids =
            Fluids.SetItem(component, new CubicComponent(fluid, Form, GasConstant));
        return new CubicMixtureEquation(Form, fluids, MixingRule.With(fluids), _options);
    }

    /// <summary>The equation for some of the components only.</summary>
    /// <param name="components">Their indices.</param>
    public CubicMixtureEquation Among(IReadOnlyList<int> components) =>
        new(Form, [.. components.Select(i => Fluids[i])], MixingRule.Among(components), _options);

    IMixtureEquation IMixtureEquation.Among(IReadOnlyList<int> components) => Among(components);

    /// <summary>The factors are those of the original.</summary>
    private static MixtureLimits CreateLimits(ImmutableArray<CubicComponent> fluids) => new(
        MinimumTemperature: 0.3 * fluids.Min(fluid => fluid.Fluid.CriticalTemperature),
        MaximumTemperature: HighestReducedTemperature * fluids.Max(fluid => fluid.Fluid.CriticalTemperature),
        MinimumPressure: 0.01 * fluids.Min(fluid => fluid.Fluid.CriticalPressure),
        MaximumPressure: 100 * fluids.Max(fluid => fluid.Fluid.CriticalPressure));
}
