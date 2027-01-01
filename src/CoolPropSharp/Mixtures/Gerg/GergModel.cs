using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Dielectric;
using CoolPropSharp.Mixtures.Gerg;
using CoolPropSharp.Mixtures.MultiFluid;
using CoolPropSharp.Mixtures.SurfaceTension;
using CoolPropSharp.Mixtures.Transport;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp;

/// <summary>
/// A natural gas or similar mixture described by GERG-2008, its predecessor GERG-2004, or its variant EOS-LNG.
/// </summary>
/// <remarks>
/// <para>
/// The form of the equation is that of <see cref="MultiFluidModel"/>, but the components have shorter equations, and all
/// numbers are those of the publication. Use it where a standard demands it. States outside of 60 K to 700 K are refused.
/// </para>
/// <para>
/// The publication has no equations for transport properties and surface tension, and no triple point. Viscosity and thermal
/// conductivity come from the residual entropy of this equation, see <see cref="MixtureOptions.UseNewerTransportModels"/>. The
/// surface tension comes from the same model as that of <see cref="MultiFluidModel"/>, with the densities of this equation.
/// </para>
/// </remarks>
public sealed class GergModel : MixtureModel
{
    private readonly ImmutableArray<FluidData> _fluids;
    private readonly HelmholtzMixture _mixture;
    private readonly MixtureOptions _options;

    private GergModel(
        GergEdition edition, ImmutableArray<FluidData> fluids, HelmholtzMixture mixture, MixtureOptions options)
    {
        _fluids = fluids;
        _mixture = mixture;
        _options = options;
        Edition = edition;
        Components = [.. fluids.Select(fluid => fluid.Identity.Name)];
        Description = FluidDescriptionFactory.Create(fluids[0]) with { IsPure = false };
    }

    /// <summary>Creates a mixture.</summary>
    /// <param name="edition">The edition of the equation.</param>
    /// <param name="names">
    /// One or more components, for example "methane" and "n-butane". Every name of the same fluid in the general library is
    /// understood as well.
    /// </param>
    /// <param name="composition">Their mole fractions.</param>
    /// <param name="options">
    /// Settings, or null for the usual ones. The gas constant is always the published one.
    /// </param>
    /// <exception cref="UnknownFluidException">A fluid does not exist, or it is not a component.</exception>
    public static GergModel Create(
        GergEdition edition, IReadOnlyList<string> names, Composition composition, MixtureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(composition);

        // With this option the mixture has the average gas constant of its components, which is the published one.
        MixtureOptions settings = (options ?? MixtureOptions.Default) with { UseUniversalGasConstant = false };
        return Create(edition, [.. names.Select(GergTables.Of(edition).Find)], composition, settings);
    }

    private static GergModel Create(
        GergEdition edition, ImmutableArray<FluidData> fluids, Composition composition, MixtureOptions options)
    {
        ImmutableArray<string> components = [.. fluids.Select(fluid => fluid.Identity.Name)];
        var equation = new MultiFluidEquation(
            [.. fluids.Select(CreateComponent)], GergTables.Of(edition).MatrixOf(components), options);

        // The tables of the publication contain neither surface tensions nor the names with which other parameters are found.
        ImmutableArray<FluidData> known =
            [.. fluids.Select(fluid => FluidLibrary.Shipped.Find(fluid.Identity.CasNumber))];
        var transport = new EntropyScaling(
            [.. fluids.Zip(known, (fluid, same) => new EntropyScalingFluid(fluid, same.Identity))]);
        var mixture = new HelmholtzMixture(
            equation,
            composition,
            options,
            transport,
            MixtureSurfaceTension.Create(fluids, known),
            new MixtureDielectricConstant(known));
        return new GergModel(edition, fluids, mixture, options);
    }

    /// <summary>The names of all components of an edition, in the order of the publication.</summary>
    /// <param name="edition">The edition of the equation.</param>
    public static IReadOnlyList<string> ComponentsOf(GergEdition edition) => GergTables.Of(edition).Names;

    /// <summary>The edition of the equation.</summary>
    public GergEdition Edition { get; }

    /// <inheritdoc/>
    public override IReadOnlyList<string> Components { get; }

    /// <inheritdoc/>
    public override Composition Composition => _mixture.Composition;

    /// <inheritdoc/>
    public override double MolarMass => _mixture.Equation.MolarMass;

    /// <inheritdoc/>
    public override FluidDescription Description { get; }

    /// <inheritdoc/>
    public override double Constant(Property property) =>
        _mixture.Constant(property) ?? throw HelmholtzMixture.NotKnown(property, Name);

    /// <inheritdoc/>
    /// <inheritdoc cref="MultiFluidModel.StateAt" path="/remarks"/>
    public override MixtureState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null) =>
        new HelmholtzMixtureState(this, _mixture, _mixture.Solve(first, firstValue, second, secondValue, imposedPhase));

    /// <inheritdoc/>
    public override GergModel WithComposition(Composition composition) =>
        new(Edition, _fluids, _mixture.With(composition), _options);

    /// <inheritdoc/>
    public override GergModel WithReferenceState(ReferenceState reference) => Create(
        Edition, ComponentReference.Change(_fluids, reference, this, _mixture.Components), Composition, _options);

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

    /// <inheritdoc/>
    internal override FluidModel PureComponent(int component) => PureGergModel.Create(
        _fluids[component], PureFluidOptions.Default with { CheckLimits = _mixture.ChecksLimits });

    private static MultiFluidComponent CreateComponent(FluidData fluid)
    {
        // The publication has no triple points. Searches need a pressure to start from, and below this one every mixture is
        // a gas in the whole range of temperatures, or so close to it that it does not matter.
        const double LowestPressure = 1;
        var component = MultiFluidComponent.Create(fluid);
        return component with
        {
            Description = component.Description with { TripleTemperature = null, TriplePressure = null },
            Limits = new MixtureLimits(
                GergTables.MinimumTemperature,
                GergTables.MaximumTemperature,
                LowestPressure,
                fluid.EquationOfState.MaximumPressure,
                IsTemperatureEnforced: true),
        };
    }
}
