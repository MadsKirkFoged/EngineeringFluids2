using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.AmmoniaWater;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp;

/// <summary>
/// A mixture of ammonia and water, as in absorption refrigerators, described by the equation that IAPWS recommends.
/// </summary>
/// <remarks>
/// <para>
/// R. Tillner-Roth and D. G. Friend, J. Phys. Chem. Ref. Data 27 (1998) 63, and IAPWS G4-01(2001). CoolProp 8.1.0 cannot
/// calculate this mixture. <see cref="Fluid.Load"/> and <see cref="Fluid.LoadMixture"/> choose this model by themselves for
/// ammonia and water without other components.
/// </para>
/// <para>
/// It is valid for all compositions up to 40 MPa, from the temperature at which the first solid forms
/// (<see cref="Property.MinimumTemperature"/>) to 700 K. A state outside this range is an extrapolation and is not refused. Gas
/// below about 240 K often has a dew point at which nearly pure water would condense, which would really be ice. Such dew points
/// are mostly refused.
/// </para>
/// <para>
/// Compared with measurements, the bubble pressure is typically wrong by 2 %, the density of the liquid by 0.4 %, its heat
/// capacity by 4 % and its speed of sound by 7 %, with much ammonia by up to 17 %. Next to the critical point the density can be
/// wrong by more than 10 %. There is no equation for the surface tension: the model for other mixtures was not tested for ammonia
/// and water, and it fails for water with organic fluids.
/// </para>
/// <para>
/// The viscosity comes from the residual entropy: X. Yang et al., Int. J. Thermophys. 43 (2022) 183. In the liquid it is right
/// within 5 % up to a mole fraction of 0.1 of ammonia, but with more of it too low: at 0.21 by 9 % to 15 %. There are no
/// measurements to compare with for liquids with more ammonia. The thermal conductivity of the liquid is that of F. N. Shamsetdinov
/// et al., Int. J. Refrig. 36 (2013) 1347, with an average deviation of 2.8 %. It is only given from 278 K to 356 K and up to
/// 20 MPa, and refused elsewhere. That of the gas comes from the residual entropy again and can be wrong by 15 %.
/// </para>
/// <para>
/// Internal energy and entropy of both pure liquids are zero at their triple points, and the enthalpy nearly so, unless another
/// reference state is chosen. With <see cref="MixtureState.CalculateExcessProperties"/>, pure water below its
/// freezing point counts as a liquid. Below about 234 K its equation has no liquid, and excess properties are refused.
/// </para>
/// </remarks>
public sealed class AmmoniaWaterModel : MixtureModel
{
    /// <summary>
    /// In Pa. At a lower pressure the first liquid of many mixtures would be water far below its freezing point, so a phase
    /// envelope cannot begin there.
    /// </summary>
    private const double LowestStartOfEnvelope = 1000;

    private readonly ImmutableArray<FluidData> _fluids;
    private readonly HelmholtzMixture _mixture;
    private readonly MixtureOptions _options;

    private AmmoniaWaterModel(ImmutableArray<FluidData> fluids, HelmholtzMixture mixture, MixtureOptions options)
    {
        _fluids = fluids;
        _mixture = mixture;
        _options = options;
        Components = [.. fluids.Select(fluid => fluid.Identity.Name)];
        Description = FluidDescriptionFactory.Create(fluids[0]) with
        {
            IsPure = false,

            // CoolProp does not have these publications. The keys are made in the same way as its others.
            References = new FluidReferences
            {
                EquationOfState = "TillnerRoth-JPCRD-1998",
                Viscosity = "Yang-IJT-2022",
                ThermalConductivity = "Shamsetdinov-IJR-2013",
            },
        };
    }

    /// <summary>Creates a mixture with ammonia as the first component.</summary>
    /// <param name="moleFractionOfAmmonia">In mol/mol, from 0 to 1.</param>
    /// <param name="options">
    /// Settings, or null for the usual ones. The gas constant is always the published one, and a phase envelope starts at 1000 Pa
    /// or more.
    /// </param>
    /// <exception cref="ArgumentException">The fraction is not between 0 and 1.</exception>
    public static AmmoniaWaterModel Create(double moleFractionOfAmmonia, MixtureOptions? options = null) => Create(
        [FluidLibrary.Shipped.Find("Ammonia"), FluidLibrary.Shipped.Find("Water")],
        new Composition(moleFractionOfAmmonia, 1 - moleFractionOfAmmonia),
        options ?? MixtureOptions.Default);

    /// <summary>Creates a mixture with ammonia as the first component from a mass fraction, as it is usual in engineering.</summary>
    /// <param name="massFractionOfAmmonia">In kg/kg, from 0 to 1.</param>
    /// <param name="options">See <see cref="Create(double, MixtureOptions?)"/>.</param>
    /// <exception cref="ArgumentException">The fraction is not between 0 and 1.</exception>
    public static AmmoniaWaterModel CreateFromMassFraction(double massFractionOfAmmonia, MixtureOptions? options = null)
    {
        if (massFractionOfAmmonia is not (>= 0 and <= 1))
        {
            throw new ArgumentException(
                InvariantText.Of($"The mass fraction {massFractionOfAmmonia} is not between 0 and 1."),
                nameof(massFractionOfAmmonia));
        }

        AmmoniaWaterParameters published = AmmoniaWaterParameters.Published;
        Composition composition = Composition.FromMasses(
            [massFractionOfAmmonia, 1 - massFractionOfAmmonia],
            [published.Ammonia.Description.MolarMass, published.Water.Description.MolarMass]);
        return Create(composition[0], options);
    }

    /// <summary>Creates a mixture.</summary>
    /// <param name="fluids">Two fluids that the equation <see cref="AmmoniaWaterEquation.Describes"/>, in any order.</param>
    /// <param name="composition">Their mole fractions.</param>
    /// <param name="options">Settings.</param>
    internal static AmmoniaWaterModel Create(
        ImmutableArray<FluidData> fluids, Composition composition, MixtureOptions options)
    {
        MixtureOptions settings = options with
        {
            EnvelopeStartingPressure = Math.Max(options.EnvelopeStartingPressure, LowestStartOfEnvelope),
        };
        AmmoniaWaterEquation equation = AmmoniaWaterEquation.Create(fluids, settings);
        var transport = new AmmoniaWaterTransport(fluids, equation.IndexOfAmmonia);
        return new AmmoniaWaterModel(
            fluids, new HelmholtzMixture(equation, composition, settings, transport), settings);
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
    /// <remarks>The hazard classes are those of the first component, as for other mixtures.</remarks>
    public override double Constant(Property property) => property == Property.MaximumPressure
        ? AmmoniaWaterParameters.Published.HighestPressure
        : _fluids[0].Environment?.HazardClass(property)
            ?? _mixture.Constant(property)
            ?? throw HelmholtzMixture.NotKnown(property, Name);

    /// <inheritdoc/>
    /// <inheritdoc cref="MultiFluidModel.StateAt" path="/remarks"/>
    public override MixtureState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null) =>
        new HelmholtzMixtureState(this, _mixture, _mixture.Solve(first, firstValue, second, secondValue, imposedPhase));

    /// <inheritdoc/>
    public override AmmoniaWaterModel WithComposition(Composition composition) =>
        new(_fluids, _mixture.With(composition), _options);

    /// <inheritdoc/>
    public override AmmoniaWaterModel WithReferenceState(ReferenceState reference) =>
        Create(ComponentReference.Change(_fluids, reference, this, _mixture.Components), Composition, _options);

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

    /// <summary>
    /// The same equation without the other component. It differs a little from the usual one for pure ammonia, so that one would
    /// give wrong excess properties.
    /// </summary>
    internal override FluidModel PureComponent(int component) =>
        WithComposition(Composition.OfOne(component, Components.Count));
}
