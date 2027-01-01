using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Dielectric;
using CoolPropSharp.Mixtures.Interactions;
using CoolPropSharp.Mixtures.MultiFluid;
using CoolPropSharp.Mixtures.SurfaceTension;
using CoolPropSharp.Mixtures.Transport;

namespace CoolPropSharp;

/// <summary>
/// A mixture described by the accurate equations of its pure components and by a few parameters for each pair of them.
/// </summary>
/// <remarks>
/// These are the most accurate equations for a mixture, if parameters were fitted for its pairs. Only for ammonia and water,
/// <see cref="AmmoniaWaterModel"/> is better. Load a model with a fluid string such as "Methane[0.9]&amp;Ethane[0.1]".
/// <see cref="GergModel"/> uses simpler equations for the components.
/// <para>
/// A state with liquid and vapour, also one with a vapour quality of 0 or 1, has a <see cref="Property.SurfaceTension"/>. It is
/// typically accurate to 3 % for hydrocarbons of similar size and to 5 % for refrigerants. The error is much larger for molecules
/// of very different size, for example carbon dioxide with decane, and close to the critical point. It is refused for mixtures with
/// water and if a component has no surface tension equation of its own. Its source is A. Metallinou Log, V. Diky and M. L. Huber,
/// Int. J. Thermophys. 44 (2023) 110. CoolProp cannot calculate it.
/// </para>
/// </remarks>
public sealed class MultiFluidModel : MixtureModel
{
    private readonly ImmutableArray<FluidData> _fluids;
    private readonly InteractionLibrary _interactions;
    private readonly MultiFluidEquation _equation;
    private readonly HelmholtzMixture _mixture;

    /// <summary>Contains the reference fluids that some models for transport properties need.</summary>
    private readonly FluidLibrary _library;

    /// <summary>The components as pure fluids. They are only created if excess properties are asked for.</summary>
    private readonly ImmutableArray<Lazy<PureFluidModel>> _pureComponents;

    private MultiFluidModel(
        ImmutableArray<FluidData> fluids,
        InteractionLibrary interactions,
        MultiFluidEquation equation,
        HelmholtzMixture mixture,
        FluidLibrary library,
        ImmutableArray<Lazy<PureFluidModel>> pureComponents)
    {
        _fluids = fluids;
        _interactions = interactions;
        _equation = equation;
        _mixture = mixture;
        _library = library;
        _pureComponents = pureComponents;
        Components = [.. fluids.Select(fluid => fluid.Identity.Name)];
        Description = PureFluids.FluidDescriptionFactory.Create(fluids[0]) with { IsPure = false };
    }

    /// <summary>
    /// Creates the mixture of some fluids. <see cref="Fluid.LoadMixture"/> does the same, except for mixtures that have a better
    /// equation of their own.
    /// </summary>
    /// <param name="names">Name, alias or CAS number of each fluid.</param>
    /// <param name="composition">Their mole fractions.</param>
    /// <param name="options">Settings, or null for those of CoolProp 8.1.0.</param>
    /// <exception cref="UnknownFluidException">
    /// There is no such fluid, or there are no parameters for a pair of them.
    /// </exception>
    public static MultiFluidModel Create(
        IReadOnlyList<string> names, Composition composition, MixtureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(composition);
        FluidLibrary library = FluidLibrary.Shipped;
        return Create([.. names.Select(library.Find)], composition, options ?? MixtureOptions.Default, library);
    }

    /// <summary>Creates the mixture of some fluids.</summary>
    /// <param name="fluids">The data of each fluid.</param>
    /// <param name="composition">Their mole fractions.</param>
    /// <param name="options">Settings.</param>
    /// <param name="library">Contains the reference fluids that some models for transport properties need.</param>
    /// <param name="interactions">Parameters of the pairs, or null for those that come with the library.</param>
    /// <exception cref="UnknownFluidException">There are no parameters for a pair of them.</exception>
    internal static MultiFluidModel Create(
        ImmutableArray<FluidData> fluids,
        Composition composition,
        MixtureOptions options,
        FluidLibrary library,
        InteractionLibrary? interactions = null)
    {
        interactions ??= options.UseNewerInteractions ? InteractionLibrary.Newer : InteractionLibrary.Shipped;
        var equation = new MultiFluidEquation(
            [.. fluids.Select(MultiFluidComponent.Create)],
            interactions.MatrixOf(fluids, options.EstimateForUnknownPairs),
            options);
        return Create(fluids, interactions, equation, composition, library);
    }

    private static MultiFluidModel Create(
        ImmutableArray<FluidData> fluids,
        InteractionLibrary interactions,
        MultiFluidEquation equation,
        Composition composition,
        FluidLibrary library)
    {
        PureFluidOptions pureOptions = PureFluidOptions.Default with { CheckLimits = equation.Options.CheckLimits };
        IMixtureTransport transport = equation.Options.UseNewerTransportModels
            ? new EntropyScaling([.. fluids.Select(fluid => new EntropyScalingFluid(fluid))])
            : new MixtureTransport(fluids, library);
        return new MultiFluidModel(
            fluids,
            interactions,
            equation,
            new HelmholtzMixture(
                equation,
                composition,
                equation.Options,
                transport,
                MixtureSurfaceTension.Create(fluids, fluids),
                new MixtureDielectricConstant(fluids)),
            library,
            [.. fluids.Select(fluid =>
                new Lazy<PureFluidModel>(() => new PureFluidModel(fluid, pureOptions, library)))]);
    }

    /// <inheritdoc/>
    public override IReadOnlyList<string> Components { get; }

    /// <inheritdoc/>
    public override Composition Composition => _mixture.Composition;

    /// <inheritdoc/>
    public override double MolarMass => _mixture.Equation.MolarMass;

    /// <inheritdoc/>
    public override FluidDescription Description { get; }

    /// <inheritdoc/>
    /// <remarks>
    /// The critical point of a mixture has to be searched, which takes many times longer than one state. The hazard classes
    /// are those of the first component, as in CoolProp: there is no rule for mixtures.
    /// </remarks>
    public override double Constant(Property property) =>
        _fluids[0].Environment?.HazardClass(property)
        ?? _mixture.Constant(property)
        ?? throw HelmholtzMixture.NotKnown(property, Name);

    /// <inheritdoc/>
    /// <remarks>
    /// An imposed phase is not checked. With temperature and pressure it selects the density; with temperature and density it
    /// only gives the result its name.
    /// </remarks>
    public override MixtureState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null) =>
        new HelmholtzMixtureState(this, _mixture, _mixture.Solve(first, firstValue, second, secondValue, imposedPhase));

    /// <inheritdoc/>
    public override MultiFluidModel WithComposition(Composition composition) =>
        new(_fluids, _interactions, _equation, _mixture.With(composition), _library, _pureComponents);

    /// <inheritdoc/>
    public override MultiFluidModel WithReferenceState(ReferenceState reference)
    {
        ImmutableArray<FluidData> fluids = ComponentReference.Change(_fluids, reference, this, _mixture.Components);
        MultiFluidEquation equation = _equation;
        for (int i = 0; i < fluids.Length; i++)
        {
            equation = equation.With(i, MultiFluidComponent.Create(fluids[i]));
        }

        return Create(fluids, _interactions, equation, Composition, _library);
    }

    /// <summary>The parameters of two components.</summary>
    /// <param name="first">Index of a component. Two of the parameters depend on the order.</param>
    /// <param name="second">Index of another one.</param>
    public BinaryInteraction InteractionBetween(int first, int second)
    {
        ThrowIfNotPair(first, second);
        return _equation.Interactions[first, second].Parameters;
    }

    /// <summary>
    /// The pairs of components whose parameters are only an estimate, as indices. It is empty unless
    /// <see cref="MixtureOptions.EstimateForUnknownPairs"/> is set.
    /// </summary>
    public IReadOnlyList<(int First, int Second)> EstimatedPairs =>
        [.. from second in Enumerable.Range(0, _fluids.Length)
            from first in Enumerable.Range(0, second)
            where _equation.Interactions[first, second].Parameters.Estimate is not null
            select (first, second)];

    /// <summary>Returns the same mixture with other parameters for two components. This model is not changed.</summary>
    /// <param name="first">Index of a component.</param>
    /// <param name="second">Index of another one.</param>
    /// <param name="interaction">The new parameters for the components in this order.</param>
    /// <exception cref="ArgumentException">
    /// A beta or gamma is not positive, or there is no departure function with this name.
    /// </exception>
    public MultiFluidModel WithInteraction(int first, int second, BinaryInteraction interaction)
    {
        ArgumentNullException.ThrowIfNull(interaction);
        ThrowIfNotPair(first, second);
        ThrowIfImpossible(interaction);
        MultiFluidEquation equation = _equation.With(
            first, second, _interactions.EquationOf(interaction with { Estimate = null }));
        return new MultiFluidModel(
            _fluids,
            _interactions,
            equation,
            new HelmholtzMixture(
                equation,
                Composition,
                equation.Options,
                _mixture.Transport,
                _mixture.SurfaceTension,
                _mixture.DielectricConstant),
            _library,
            _pureComponents);
    }

    /// <summary>The data of a component, for example with a replaced equation.</summary>
    internal FluidData DataOf(int component)
    {
        ThrowIfNotComponent(component);
        return _fluids[component];
    }

    /// <summary>
    /// Returns the same mixture with other data for one component. The parameters of all pairs stay as they are.
    /// </summary>
    /// <param name="component">Index of the component.</param>
    /// <param name="fluid">The new data.</param>
    internal MultiFluidModel WithData(int component, FluidData fluid)
    {
        ThrowIfNotComponent(component);
        return Create(
            _fluids.SetItem(component, fluid),
            _interactions,
            _equation.With(component, MultiFluidComponent.Create(fluid)),
            Composition,
            _library);
    }

    /// <inheritdoc/>
    internal override FluidModel PureComponent(int component) => _pureComponents[component].Value;

    /// <inheritdoc/>
    public override IReadOnlyList<IdealCurvePoint> CalculateIdealCurve(IdealCurve curve) =>
        _mixture.CalculateIdealCurve(curve);

    /// <inheritdoc/>
    public override PhaseEnvelope CalculatePhaseEnvelope() => _mixture.CalculatePhaseEnvelope();

    /// <inheritdoc/>
    public override PhaseDiagram CalculatePhaseDiagram(Property property, double value) =>
        _mixture.CalculatePhaseDiagram(property, value);

    /// <inheritdoc/>
    public override IReadOnlyList<CriticalPoint> FindCriticalPoints() => _mixture.FindCriticalPoints();

    /// <inheritdoc/>
    public override IReadOnlyList<SpinodalPoint> CalculateSpinodal() => _mixture.CalculateSpinodal();

    private static void ThrowIfImpossible(BinaryInteraction interaction)
    {
        double[] means = [
            interaction.TemperatureBeta,
            interaction.TemperatureGamma,
            interaction.VolumeBeta,
            interaction.VolumeGamma];
        if (!means.All(value => value > 0 && double.IsFinite(value)) || !double.IsFinite(interaction.DepartureFactor))
        {
            throw new ArgumentException(
                InvariantText.Of(
                    $"Every beta and gamma must be positive, and the departure factor must be a number, but beta_T is "
                    + $"{interaction.TemperatureBeta}, gamma_T {interaction.TemperatureGamma}, beta_v {interaction.VolumeBeta}, "
                    + $"gamma_v {interaction.VolumeGamma} and F {interaction.DepartureFactor}."),
                nameof(interaction));
        }
    }
}
