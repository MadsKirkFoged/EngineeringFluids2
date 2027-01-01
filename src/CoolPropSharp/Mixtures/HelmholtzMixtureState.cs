using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.Dielectric;
using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.Mixtures.SurfaceTension;
using CoolPropSharp.Mixtures.Transport;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Mixtures;

/// <summary>A state of a mixture that is described by an equation for the Helmholtz energy.</summary>
/// <remarks>
/// Energies of a mixture of liquid and vapour are sums over both phases. Properties that describe how a substance reacts to
/// a change, such as heat capacities and the speed of sound, are not available there. At a vapour quality of exactly 0 or 1
/// they are those of the saturated phase.
/// </remarks>
internal sealed class HelmholtzMixtureState : MixtureState
{
    private readonly MixtureModel _model;
    private readonly HelmholtzMixture _mixture;
    private readonly PhasePoint _point;
    private readonly double? _quality;

    /// <summary>The mixture as if it were uniform. For a single or a saturated phase this is exact.</summary>
    private readonly HomogeneousState _uniform;

    private readonly Lazy<PartialProperties> _partial;
    private readonly HelmholtzMixtureState? _liquid;
    private readonly HelmholtzMixtureState? _vapour;

    /// <param name="model">The model that is reported as the origin of the state.</param>
    /// <param name="mixture">Its equation and composition.</param>
    /// <param name="condition">The solved state.</param>
    public HelmholtzMixtureState(MixtureModel model, HelmholtzMixture mixture, MixtureFlashResult condition)
    {
        _model = model;
        _mixture = mixture;
        _point = condition.Overall;
        Phase = condition.Phase;
        _uniform = mixture.Equation.At(_point.Temperature, _point.Density);
        _partial = new Lazy<PartialProperties>(
            () => new PartialProperties(mixture.AtComposition, _point.Temperature, _point.Density));
        if (condition.Boiling is { } boiling)
        {
            _quality = boiling.Quality;
            _liquid = CreateSaturated(boiling.Liquid, Phase.Liquid);
            _vapour = CreateSaturated(boiling.Vapour, Phase.Gas);
        }
    }

    /// <inheritdoc/>
    public override MixtureModel Model => _model;

    /// <inheritdoc/>
    public override double Temperature => _point.Temperature;

    /// <inheritdoc/>
    public override double Pressure => _point.Pressure;

    /// <inheritdoc/>
    public override double MolarDensity => _point.Density;

    /// <inheritdoc/>
    public override double? VapourQuality => _quality;

    /// <inheritdoc/>
    public override Phase Phase { get; }

    /// <inheritdoc/>
    public override MixtureState? Liquid => _liquid;

    /// <inheritdoc/>
    public override MixtureState? Vapour => _vapour;

    /// <summary>Whether liquid and vapour are both present.</summary>
    private bool HasTwoPhases => _quality is > 0 and < 1;

    /// <inheritdoc/>
    public override double this[Property property] => property switch
    {
        Property.Temperature => Temperature,
        Property.Pressure => Pressure,
        Property.MolarDensity => MolarDensity,
        Property.MassDensity => MassDensity,
        Property.Phase => (double)Phase,
        Property.MolarQuality => _quality ?? throw HasNoQuality(),
        Property.MassQuality => MassQuality(),
        Property.SurfaceTension => RequireFinite("surface tension", SurfaceTension()),
        Property.Viscosity or Property.ThermalConductivity or Property.PrandtlNumber
            or Property.KinematicViscosity or Property.ThermalDiffusivity => RequireFinite(
                $"property {property}", TransportProperty(property)),
        Property.DielectricConstant => DielectricConstant(),
        Property.CrossSecondVirialCoefficient => _mixture.CrossSecondVirialCoefficientAt(Temperature),
        Property.SaturationPressureSlope
            or Property.MolarHeatOfVaporisation or Property.MassHeatOfVaporisation
            or Property.MolarHeatOfVaporisationAtConstantTemperature or Property.MassHeatOfVaporisationAtConstantTemperature
            or Property.MolarSaturationHeatCapacity or Property.MassSaturationHeatCapacity =>
            RequireFinite($"property {property}", PropertyOfSaturation(property)),
        _ when property.IsConstantOfFluid() => _model.Constant(property),
        _ => RequireFinite(
            $"property {property}", HasTwoPhases ? ValueInTwoPhases(property) : ValueInOnePhase(property)),
    };

    /// <inheritdoc/>
    public override double PartialDerivative(Property of, Property withRespectTo, Property heldConstant) =>
        HasTwoPhases
            ? throw NoDerivativesInTwoPhases()
            : _uniform.PartialDerivative(of, withRespectTo, heldConstant);

    /// <inheritdoc/>
    public override double SecondPartialDerivative(
        Property of, Property withRespectTo, Property heldConstant,
        Property thenWithRespectTo, Property thenHeldConstant) =>
        HasTwoPhases
            ? throw NoDerivativesInTwoPhases()
            : _uniform.SecondPartialDerivative(of, withRespectTo, heldConstant, thenWithRespectTo, thenHeldConstant);

    /// <summary>
    /// Returns a derivative along the bubble line (quality 0) or the dew line (quality 1) at constant composition, for example
    /// the slope of the phase envelope.
    /// </summary>
    /// <inheritdoc/>
    public override double SaturationDerivative(Property of, Property withRespectTo) => RequireFinite(
        $"derivative of {of} along the saturation curve", FindBoilingLine().Derivative(of, withRespectTo));

    /// <inheritdoc/>
    public override double FugacityOf(int component)
    {
        _model.ThrowIfNotComponent(component);
        return HasTwoPhases
            ? Between(_liquid!.FugacityOf(component), _vapour!.FugacityOf(component))
            : RequireFinite("fugacity", _partial.Value.Fugacity(component));
    }

    /// <inheritdoc/>
    public override double FugacityCoefficientOf(int component)
    {
        _model.ThrowIfNotComponent(component);
        if (HasTwoPhases)
        {
            throw TwoPhaseProperties.NotDefined("fugacity coefficient");
        }

        return Pressure > 0
            ? RequireFinite("fugacity coefficient", _partial.Value.FugacityCoefficient(component, Pressure))
            : throw new PropertyNotAvailableException(
                $"There is no fugacity coefficient at the negative pressure {Pressure} Pa.");
    }

    /// <inheritdoc/>
    public override double ChemicalPotentialOf(int component)
    {
        _model.ThrowIfNotComponent(component);
        if (_model.Composition[component] == 0)
        {
            throw new PropertyNotAvailableException(
                $"{_model.Components[component]} has no chemical potential, because the mixture does not contain any.");
        }

        return HasTwoPhases
            ? Between(_liquid!.ChemicalPotentialOf(component), _vapour!.ChemicalPotentialOf(component))
            : _partial.Value.ChemicalPotential(component);
    }

    /// <inheritdoc/>
    public override double TangentPlaneDistance(Composition other)
    {
        // Both phases of an equilibrium have the same fugacities.
        PartialProperties present = HasTwoPhases ? _liquid!._partial.Value : _partial.Value;
        return _mixture.TangentPlaneDistance(present, Temperature, Pressure, other);
    }

    private HelmholtzMixtureState CreateSaturated(MixturePhase phase, Phase name)
    {
        var condition = new MixtureFlashResult(phase.Point, name);

        // Liquid and vapour of a pure fluid have its own composition, so the equation is ready.
        bool isSame = phase.Composition.AsSpan().SequenceEqual(_mixture.Composition.AsSpan());
        return isSame
            ? new HelmholtzMixtureState(_model, _mixture, condition)
            : new HelmholtzMixtureState(
                _model.WithComposition(phase.Composition), _mixture.With(phase.Composition), condition);
    }

    /// <summary>The bubble line or the dew line, on which the state is.</summary>
    private BoilingLine FindBoilingLine()
    {
        HelmholtzMixtureState other = _quality switch
        {
            0 => _vapour!,
            1 => _liquid!,
            _ => throw new PropertyNotAvailableException(
                "The derivatives along the bubble line or the dew line of a mixture need a vapour quality of 0 or 1."),
        };
        return new BoilingLine(_uniform, _partial.Value, other._partial.Value, other._mixture.Composition);
    }

    private double PropertyOfSaturation(Property property)
    {
        (Property molar, double factor) = MolarBasis.Of(property, _model.MolarMass);
        return factor * (molar switch
        {
            Property.SaturationPressureSlope => FindBoilingLine().Slope,
            Property.MolarSaturationHeatCapacity => _uniform.HeatCapacityAlong(FindBoilingLine().Slope),
            Property.MolarHeatOfVaporisation => HeatOfVaporisation.At(this, Property.Pressure),
            _ => HeatOfVaporisation.At(this, Property.Temperature),
        });
    }

    /// <summary>
    /// The equation gives the pressure of a cold liquid as a tiny difference between large terms. The pressure of the state is
    /// more exact, so it is used where the pressure is a factor: see 02-7.4 in docs/DIFFERENCES.md.
    /// </summary>
    private double ValueInOnePhase(Property property) => property switch
    {
        Property.CompressibilityFactor => CompressibilityFactor,
        Property.IsentropicExpansionCoefficient => _uniform[property] * (_uniform.Pressure / Pressure),
        _ => _uniform[property],
    };

    /// <summary>
    /// Virial coefficients, properties of the ideal gas and the terms of the equation of state are functions of temperature,
    /// density and composition alone, whether the mixture is uniform or not. The others are not: see 05-B10 in
    /// docs/DIFFERENCES.md.
    /// </summary>
    private double ValueInTwoPhases(Property property)
    {
        (Property molar, double factor) = MolarBasis.Of(property, _model.MolarMass);
        return molar switch
        {
            Property.CompressibilityFactor => CompressibilityFactor,
            Property.ResidualMolarEnthalpy => factor * Total(Property.ResidualMolarEnthalpy),
            Property.ResidualMolarEntropy =>
                factor * (Total(Property.MolarEntropy) - _uniform[Property.IdealGasMolarEntropy]),
            Property.ResidualMolarGibbsEnergy => factor * (Total(Property.MolarGibbsEnergy)
                - _uniform[Property.IdealGasMolarEnthalpy] + Temperature * _uniform[Property.IdealGasMolarEntropy]),
            Property.ResidualMolarInternalEnergy => factor * Total(Property.ResidualMolarInternalEnergy),
            Property.ResidualMolarHelmholtzEnergy =>
                factor * (Total(Property.MolarHelmholtzEnergy) - _uniform[Property.IdealGasMolarHelmholtzEnergy]),
            Property.ResidualPressure => Pressure - MolarDensity * _mixture.Equation.GasConstant * Temperature,

            _ when TwoPhaseProperties.NeedsSinglePhase(molar) => throw TwoPhaseProperties.NotDefined(property),

            _ => TwoPhaseProperties.AddsUp(molar) ? factor * Total(molar) : _uniform[property],
        };
    }

    private double CompressibilityFactor =>
        Pressure / (MolarDensity * _mixture.Equation.GasConstant * Temperature);

    /// <summary>A molar property of both phases together.</summary>
    private double Total(Property molar) => Between(_liquid!._uniform[molar], _vapour!._uniform[molar]);

    /// <summary>The average, weighted with the amounts of liquid and vapour.</summary>
    private double Between(double ofLiquid, double ofVapour)
    {
        double quality = _quality!.Value;
        return (1 - quality) * ofLiquid + quality * ofVapour;
    }

    private double MassQuality()
    {
        double quality = _quality ?? throw HasNoQuality();
        double vapour = quality * _vapour!.Model.MolarMass;
        return vapour / (vapour + (1 - quality) * _liquid!.Model.MolarMass);
    }

    private double SurfaceTension()
    {
        MixtureSurfaceTension equation = _mixture.SurfaceTension ?? throw new PropertyNotAvailableException(
            $"The model of {_model.Name} has no equation for the surface tension.");
        return _liquid is { } liquid && _vapour is { } vapour
            ? equation.At(
                Temperature,
                (liquid._mixture.AtComposition, liquid.MolarDensity),
                (vapour._mixture.AtComposition, vapour.MolarDensity))
            : throw new PropertyNotAvailableException(
                $"The surface tension belongs to the surface between liquid and vapour, but the mixture is {Phase}. Create the "
                + $"state from the vapour quality and the pressure or temperature.");
    }

    private double DielectricConstant()
    {
        MixtureDielectricConstant equation = _mixture.DielectricConstant ?? throw new PropertyNotAvailableException(
            $"The model of {_model.Name} has no equation for the dielectric constant.");
        return HasTwoPhases
            ? throw TwoPhaseProperties.NotDefined(Property.DielectricConstant)
            : equation.At(_mixture.Composition, Temperature, MolarDensity);
    }

    private double TransportProperty(Property property)
    {
        if (HasTwoPhases)
        {
            throw TwoPhaseProperties.NotDefined(property);
        }

        IMixtureTransport transport = _mixture.Transport ?? throw new PropertyNotAvailableException(
            $"The model of {_model.Name} has no equations for the property {property}.");
        var state = new MixtureTransportState(_mixture.Equation, _uniform, Pressure, _mixture.Composition);
        return property switch
        {
            Property.Viscosity => transport.ViscosityAt(state),
            Property.ThermalConductivity => transport.ConductivityAt(state),
            Property.KinematicViscosity => transport.ViscosityAt(state) / MassDensity,
            Property.ThermalDiffusivity => transport.ConductivityAt(state) / (MolarDensity * _uniform.IsobaricHeatCapacity),
            _ => _uniform[Property.MassIsobaricHeatCapacity]
                * transport.ViscosityAt(state) / transport.ConductivityAt(state),
        };
    }

    private double RequireFinite(string name, double value) => double.IsFinite(value)
        ? value
        : throw new PropertyNotAvailableException(
            $"The {name} has no finite value at {Temperature} K and {MolarDensity} mol/m³.");

    private PropertyNotAvailableException HasNoQuality() =>
        new($"The fluid is {Phase}, so it has no vapour quality.");

    private static PropertyNotAvailableException NoDerivativesInTwoPhases() => new(
        "There are no partial derivatives for a mixture of liquid and vapour, because the composition of both changes. "
        + "Those of each phase are available.");
}
