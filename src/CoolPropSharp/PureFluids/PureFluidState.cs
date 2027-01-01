using CoolPropSharp.Helmholtz;
using CoolPropSharp.PureFluids;
using CoolPropSharp.Transport;
using CoolPropSharp.Transport.CorrespondingStates;

namespace CoolPropSharp;

/// <summary>A pure fluid, or a blend that is treated as one, at one condition.</summary>
/// <remarks>
/// <para>
/// For a mixture of liquid and vapour, properties such as enthalpy and volume are those of both phases together.
/// Heat capacities, compressibilities and the speed of sound have no meaning there, and asking for them is an error.
/// At a vapour quality of exactly 0 or 1 they are those of the saturated phase.
/// </para>
/// <para>Create a state with <see cref="PureFluidModel.StateAt"/>.</para>
/// </remarks>
public sealed class PureFluidState : FluidState
{
    private readonly PureFluidModel _model;
    private readonly FlashResult _condition;

    /// <summary>See <see cref="Uniform"/>.</summary>
    private HomogeneousState? _uniform;

    /// <summary>Liquid and vapour, or null for a single phase.</summary>
    private readonly TwoPhaseProperties? _boiling;

    /// <summary>See <see cref="StateForTransport"/>. Null as long as nobody has asked for a transport property.</summary>
    private TransportState? _transportState;

    internal PureFluidState(PureFluidModel model, FlashResult condition)
    {
        _model = model;
        _condition = condition;
        _boiling = condition.Boiling;
        _uniform = condition.Uniform;
    }

    /// <inheritdoc/>
    public override FluidModel Model => _model;

    /// <inheritdoc/>
    public override double Temperature => _condition.Temperature;

    /// <inheritdoc/>
    public override double Pressure => _condition.Pressure;

    /// <inheritdoc/>
    public override double MolarDensity => _condition.Density;

    /// <inheritdoc/>
    public override double? VapourQuality => _boiling?.Quality;

    /// <inheritdoc/>
    public override Phase Phase => _condition.Phase;

    /// <inheritdoc/>
    public override double this[Property property] => property switch
    {
        Property.Temperature => Temperature,
        Property.Pressure => Pressure,
        Property.MolarDensity => MolarDensity,
        Property.MassDensity => MassDensity,
        Property.Phase => (double)Phase,
        Property.MolarQuality or Property.MassQuality => VapourQuality ?? throw new PropertyNotAvailableException(
            $"The fluid is {Phase}, so it has no vapour quality."),
        Property.SurfaceTension => SurfaceTension(),
        Property.Viscosity or Property.ThermalConductivity or Property.PrandtlNumber
            or Property.KinematicViscosity or Property.ThermalDiffusivity =>
            RequireFinite(property, TransportProperty(property)),
        Property.DielectricConstant => _model.DielectricConstantAt(Temperature, SinglePhase().Density),
        Property.SaturationPressureSlope
            or Property.MolarHeatOfVaporisation or Property.MassHeatOfVaporisation
            or Property.MolarHeatOfVaporisationAtConstantTemperature or Property.MassHeatOfVaporisationAtConstantTemperature
            or Property.MolarSaturationHeatCapacity or Property.MassSaturationHeatCapacity => RequireFinite(
                property, SaturationCurveProperties.ValueOf(property, _model.Equations.Saturation, RequireBoiling())),
        _ when s_constants.Contains(property) => _model.Constant(property),
        _ => RequireFinite(property, IsMixture ? ValueInMixture(property) : ValueInOnePhase(property)),
    };

    /// <summary>
    /// Fugacity divided by pressure. It is 1 for an ideal gas, and the same for a liquid and the vapour above it.
    /// </summary>
    /// <remarks>
    /// For a liquid, the pressure is that of the state. The equation itself gives the tiny pressure of a cold liquid as a difference
    /// of large terms, which can be wrong by a percent. For a gas, the equation is exact, but a saturation table can be wrong: see
    /// <see cref="PureFluidOptions.UseSuperancillaries"/>.
    /// </remarks>
    /// <exception cref="PropertyNotAvailableException">
    /// Liquid and vapour are both present. Ask for one of them with a quality of 0 or 1.
    /// </exception>
    public double FugacityCoefficient => IsMixture
        ? throw TwoPhaseProperties.NotDefined(nameof(FugacityCoefficient))
        : Uniform.Fugacity / (IsDense ? Pressure : Uniform.Pressure);

    /// <summary>
    /// In Pa. The pressure that an ideal gas of the same temperature needs to have the same chemical potential.
    /// </summary>
    public double Fugacity => IsMixture
        ? _boiling!.Between(_boiling.Liquid.Fugacity, _boiling.Vapour.Fugacity)
        : Uniform.Fugacity;

    /// <summary>Chemical potential in J/mol. For a single substance it equals the molar Gibbs energy.</summary>
    public double ChemicalPotential => this[Property.MolarGibbsEnergy];

    /// <summary>Returns a partial derivative at constant heldConstant.</summary>
    /// <remarks>
    /// For a mixture of liquid and vapour the phases stay in equilibrium. The derivatives of density with respect to
    /// enthalpy and pressure, which dynamic simulations need, are the most common ones. At a quality of exactly 0 or 1,
    /// the derivative is that of the liquid or the vapour alone; <see cref="TwoPhaseDerivative"/> gives the other one.
    /// </remarks>
    /// <inheritdoc/>
    public override double PartialDerivative(Property of, Property withRespectTo, Property heldConstant) => IsMixture
        ? _boiling!.PartialDerivative(of, withRespectTo, heldConstant)
        : Uniform.PartialDerivative(of, withRespectTo, heldConstant);

    /// <inheritdoc/>
    public override double SecondPartialDerivative(
        Property of, Property withRespectTo, Property heldConstant,
        Property thenWithRespectTo, Property thenHeldConstant) => IsMixture
        ? throw new PropertyNotAvailableException(
            $"There are no general second derivatives for a mixture of liquid and vapour. "
            + $"{nameof(SecondTwoPhaseDerivative)} gives that of density.")
        : Uniform.SecondPartialDerivative(of, withRespectTo, heldConstant, thenWithRespectTo, thenHeldConstant);

    /// <summary>
    /// Returns a derivative along the saturation curve at constant vapour quality, for example the slope of the
    /// vapour pressure curve.
    /// </summary>
    /// <inheritdoc/>
    public override double SaturationDerivative(Property of, Property withRespectTo)
    {
        TwoPhaseProperties boiling = RequireBoiling();
        double withPressure = IsMixture
            ? boiling.GradientOf(of).X
            : boiling.AlongSaturation(Uniform, of);
        return withRespectTo switch
        {
            Property.Pressure => withPressure,
            Property.Temperature => withPressure / boiling.SlopeOfTemperature,
            _ => throw new PropertyNotAvailableException(
                $"Along the saturation curve, a derivative is taken with respect to pressure or temperature, not "
                + $"{withRespectTo}."),
        };
    }

    /// <summary>
    /// Returns the second derivative of a property with respect to pressure along the saturation curve, d²y/dp², for a
    /// saturated liquid or a saturated vapour.
    /// </summary>
    /// <param name="of">Temperature, density, enthalpy, entropy or internal energy.</param>
    /// <exception cref="PropertyNotAvailableException">
    /// The vapour quality is not exactly 0 or 1, or there is no such derivative of the property.
    /// </exception>
    public double SecondSaturationDerivative(Property of)
    {
        TwoPhaseProperties boiling = RequireBoiling();
        return IsMixture
            ? throw new PropertyNotAvailableException(
                $"The second derivative along the saturation curve needs a vapour quality of 0 or 1, not "
                + $"{boiling.Quality}.")
            : SaturationCurvature.Of(boiling, Uniform, of);
    }

    /// <summary>
    /// Returns a partial derivative of the mixture of liquid and vapour. At a quality of 0 or 1 this is the limit from
    /// inside the two-phase region, which differs from that of the uniform phase.
    /// </summary>
    /// <param name="of">The property that changes.</param>
    /// <param name="withRespectTo">The property that is varied.</param>
    /// <param name="heldConstant">The property that stays the same.</param>
    /// <exception cref="PropertyNotAvailableException">The fluid is not saturated.</exception>
    public double TwoPhaseDerivative(Property of, Property withRespectTo, Property heldConstant) =>
        RequireBoiling().PartialDerivative(of, withRespectTo, heldConstant);

    /// <summary>
    /// Returns the derivative of density with respect to enthalpy and pressure of a mixture of liquid and vapour,
    /// d²rho/(dh·dp), in mol²/(m³·J·Pa).
    /// </summary>
    /// <exception cref="PropertyNotAvailableException">The fluid is not saturated.</exception>
    public double SecondTwoPhaseDerivative() => SaturationCurvature.OfDensity(RequireBoiling());

    /// <summary>
    /// Returns a density that changes smoothly where the liquid starts to boil. Dynamic simulations need it, because
    /// the real density has a kink there.
    /// </summary>
    /// <param name="endQuality">
    /// The vapour quality up to which the real density is replaced by a cubic polynomial. That of the state must not
    /// be larger.
    /// </param>
    /// <exception cref="PropertyNotAvailableException">The fluid is not saturated.</exception>
    /// <exception cref="OutOfRangeException">
    /// The quality of the state is larger than <paramref name="endQuality"/>.
    /// </exception>
    public SplinedDensity SplinedDensity(double endQuality) => new(RequireBoiling(), endQuality);

    /// <summary>
    /// Returns the parts of which the viscosity in Pa·s is the sum: that of the dilute gas and those of the density.
    /// </summary>
    /// <exception cref="PropertyNotAvailableException">
    /// The model of this fluid has no separate parts, there is no model, or liquid and vapour are both present.
    /// </exception>
    public TransportContributions ViscosityContributions() => SeparateContributions(_model.Transport.Viscosity);

    /// <summary>
    /// Returns the parts of which the thermal conductivity in W/(m·K) is the sum: that of the dilute gas, that of the
    /// density, and the enhancement near the critical point.
    /// </summary>
    /// <inheritdoc cref="ViscosityContributions" path="/exception"/>
    public TransportContributions ConductivityContributions() =>
        SeparateContributions(_model.Transport.Conductivity);

    /// <summary>
    /// Finds the state of another fluid at which it has the same compressibility factor and the same reduced residual
    /// Helmholtz energy.
    /// </summary>
    /// <param name="reference">The other fluid.</param>
    /// <param name="guess">
    /// Where the search starts, or null to start at the same distance from the critical point.
    /// </param>
    /// <exception cref="SolutionNotFoundException">
    /// There is no such state, or none was found. This is common for dilute gases.
    /// </exception>
    public ConformalState FindConformalState(PureFluidModel reference, ConformalState? guess = null)
    {
        ArgumentNullException.ThrowIfNull(reference);
        TransportFluid other = reference.Transport.Fluid;
        TransportState state = StateForTransport();
        return ConformalStateSolver.Find(state, other, guess ?? ConformalStateSolver.FirstGuess(state, other))
            ?? throw new SolutionNotFoundException(
                $"No state of {reference.Name} was found that corresponds to {_model.Name} at {Temperature} K and "
                + $"{MolarDensity} mol/m³.");
    }

    /// <summary>
    /// The fluid as if it were uniform. For a saturated phase this is exact. It is calculated when it is needed for the first
    /// time, unless the search has done it already.
    /// </summary>
    private HomogeneousState Uniform => _uniform ??= _boiling?.Quality switch
    {
        0 => _boiling.Liquid,
        1 => _boiling.Vapour,
        _ => _model.Equations.Equation.At(_condition.Temperature, _condition.Density),
    };

    /// <summary>Whether liquid and vapour are both present.</summary>
    private bool IsMixture => _boiling is { Quality: > 0 and < 1 };

    /// <summary>Whether the fluid is denser than at the critical point, as every liquid is.</summary>
    private bool IsDense => MolarDensity > _model.Equations.Limits.CriticalDensity;

    private double SurfaceTension() => Phase is Phase.TwoPhase or Phase.CriticalPoint
        ? _model.SurfaceTensionAt(Temperature)
        : throw new PropertyNotAvailableException(
            $"The surface tension belongs to the surface between liquid and vapour, but the fluid is {Phase}. Create "
            + $"the state from the vapour quality and the pressure or temperature.");

    private double TransportProperty(Property property)
    {
        TransportState state = StateForTransport();
        TransportEquations transport = _model.Transport;
        return property switch
        {
            Property.Viscosity => transport.ViscosityOf(state),
            Property.ThermalConductivity => transport.ConductivityOf(state),
            Property.KinematicViscosity => transport.ViscosityOf(state) / SinglePhase()[Property.MassDensity],
            Property.ThermalDiffusivity => transport.ConductivityOf(state)
                / (SinglePhase().Density * SinglePhase().IsobaricHeatCapacity),
            _ => SinglePhase()[Property.MassIsobaricHeatCapacity]
                * transport.ViscosityOf(state) / transport.ConductivityOf(state),
        };
    }

    private TransportContributions SeparateContributions(TransportModel model) => model is SumOfContributions sum
        ? sum.ContributionsAt(StateForTransport())
        : throw new PropertyNotAvailableException(
            $"This model of {_model.Name} is not a sum of contributions. Only the total is available.");

    private TransportState StateForTransport() =>
        _transportState ??= new TransportState(_model.Transport, SinglePhase(), Pressure);

    /// <summary>
    /// The phase for properties that a mixture of liquid and vapour does not have, such as viscosity. If the other phase is only
    /// there by a rounding error, this is the saturated phase: see 04-1.3 in docs/DIFFERENCES.md.
    /// </summary>
    private HomogeneousState SinglePhase()
    {
        const double RoundingError = 1e-9;
        if (!IsMixture)
        {
            return Uniform;
        }

        double quality = _boiling!.Quality;
        return quality <= RoundingError && VolumeShareOfVapour(_boiling) <= NegligibleVolumeShare ? _boiling.Liquid
            : quality >= 1 - RoundingError ? _boiling.Vapour
            : throw new PropertyNotAvailableException(
                $"Viscosity, thermal conductivity and dielectric constant are not defined for a mixture of liquid and "
                + $"vapour (vapour quality {quality}). Use the saturated liquid with quality 0 "
                + $"or the saturated vapour with quality 1.");
    }

    /// <summary>
    /// In a cold fluid a billionth of vapour can take most of the volume. A thousandth of it changes the viscosity of a liquid by
    /// about 0.25 %, which is less than the uncertainty of every correlation.
    /// </summary>
    private const double NegligibleVolumeShare = 1e-3;

    private static double VolumeShareOfVapour(TwoPhaseProperties boiling) =>
        boiling.Quality * boiling.Density / boiling.Phases.Vapour.Density;

    /// <summary>Properties that are constants of the fluid but can also be asked of a state.</summary>
    private static readonly HashSet<Property> s_constants =
        [.. Enum.GetValues<Property>().Where(property => property.IsConstantOfFluid())];

    /// <summary>
    /// The equation of state calculates the pressure of a cold liquid as a tiny difference between large terms. The
    /// pressure of the state is more exact, so it is used where the pressure is a factor: see 02-7.4 in
    /// docs/DIFFERENCES.md.
    /// </summary>
    private double ValueInOnePhase(Property property) => property switch
    {
        Property.CompressibilityFactor when IsDense => CompressibilityFactor,
        Property.IsentropicExpansionCoefficient => Uniform[property] * (Uniform.Pressure / Pressure),
        _ => Uniform[property],
    };

    private double CompressibilityFactor =>
        Pressure / (MolarDensity * _model.Equations.Equation.GasConstant * Temperature);

    /// <summary>
    /// The original evaluates every property as if the fluid were uniform. That is right for the ideal gas, for virial
    /// coefficients and for the terms of the equation of state, which are functions of temperature and density alone.
    /// For the others see 05-B10 in docs/DIFFERENCES.md.
    /// </summary>
    private double ValueInMixture(Property property)
    {
        TwoPhaseProperties mixture = _boiling!;
        (Property molar, double factor) = MolarBasis.Of(property, _model.MolarMass);
        switch (molar)
        {
            case Property.MolarIsochoricHeatCapacity:
                double heatCapacity = mixture.PartialDerivative(
                    Property.MolarInternalEnergy, Property.Temperature, Property.MolarDensity);
                return property == molar ? heatCapacity : heatCapacity / _model.MolarMass;

            case Property.CompressibilityFactor:
                return CompressibilityFactor;
            case Property.ResidualMolarEnthalpy:
                return factor * (mixture[Property.MolarEnthalpy] - Uniform[Property.IdealGasMolarEnthalpy]);
            case Property.ResidualMolarEntropy:
                return factor * (mixture[Property.MolarEntropy] - Uniform[Property.IdealGasMolarEntropy]);
            case Property.ResidualMolarGibbsEnergy:
                return factor * (mixture[Property.MolarGibbsEnergy]
                    - Uniform[Property.IdealGasMolarEnthalpy]
                    + Temperature * Uniform[Property.IdealGasMolarEntropy]);
            case Property.ResidualMolarInternalEnergy:
                return factor * (mixture[Property.MolarInternalEnergy] - Uniform[Property.IdealGasMolarInternalEnergy]);
            case Property.ResidualMolarHelmholtzEnergy:
                return factor * (mixture[Property.MolarHelmholtzEnergy] - Uniform[Property.IdealGasMolarHelmholtzEnergy]);
            case Property.ResidualPressure:
                return Pressure - MolarDensity * _model.Equations.Equation.GasConstant * Temperature;

            case var _ when TwoPhaseProperties.NeedsSinglePhase(molar):
                throw TwoPhaseProperties.NotDefined(property);

            default:
                return TwoPhaseProperties.AddsUp(molar) ? mixture[property] : Uniform[property];
        }
    }

    private TwoPhaseProperties RequireBoiling() => _boiling ?? throw new PropertyNotAvailableException(
        $"This property needs a saturated state, but the fluid is {Phase}. "
        + $"Create the state with a vapour quality as input.");

    /// <summary>At the critical point, for example, the heat capacity at constant pressure is infinite.</summary>
    private double RequireFinite(Property property, double value) => double.IsFinite(value)
        ? value
        : throw new PropertyNotAvailableException(
            $"The property {property} has no finite value at {Temperature} K and {MolarDensity} mol/m³.");
}
