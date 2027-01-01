using CoolPropSharp.Mixtures;
using CoolPropSharp.PcSaft;
using CoolPropSharp.PcSaft.Equilibrium;

namespace CoolPropSharp;

/// <summary>A substance or mixture at one condition, calculated with PC-SAFT.</summary>
internal sealed class PcSaftState : MixtureState
{
    /// <summary>One entry for a uniform state, otherwise liquid and vapour.</summary>
    private readonly Part[] _parts;
    private readonly PcSaftModel _model;

    /// <param name="model">The model of the whole mixture.</param>
    /// <param name="result">What was found, for those components that are present.</param>
    public PcSaftState(PcSaftModel model, FlashResult result)
    {
        _model = model;
        Pressure = result.Pressure;
        Phase = result.Phase;
        if (result.Pair is { } pair)
        {
            VapourQuality = pair.Quality;
            Temperature = pair.Temperature;
            MolarDensity = pair.Density;
            _parts = [PartOf(pair.Liquid, 1 - pair.Quality), PartOf(pair.Vapour, pair.Quality)];
        }
        else
        {
            Temperature = result.Uniform!.Temperature;
            MolarDensity = result.Uniform.Density;
            _parts = [PartOf(result.Uniform, share: 1)];
        }
    }

    /// <summary>A state of a single phase that is saturated.</summary>
    private PcSaftState(PcSaftModel model, double pressure, UniformPhase phase, Phase name)
    {
        _model = model;
        Pressure = pressure;
        Phase = name;
        Temperature = phase.Temperature;
        MolarDensity = phase.Density;
        _parts = [new Part(phase, 1)];
    }

    /// <inheritdoc/>
    public override MixtureModel Model => _model;

    /// <inheritdoc/>
    public override double Temperature { get; }

    /// <inheritdoc/>
    public override double Pressure { get; }

    /// <inheritdoc/>
    public override double MolarDensity { get; }

    /// <inheritdoc/>
    public override double? VapourQuality { get; }

    /// <inheritdoc/>
    public override Phase Phase { get; }

    /// <inheritdoc/>
    public override MixtureState? Liquid => IsUniform ? null : SaturatedState(_parts[0].Phase, Phase.Liquid);

    /// <inheritdoc/>
    public override MixtureState? Vapour => IsUniform ? null : SaturatedState(_parts[1].Phase, Phase.Gas);

    private bool IsUniform => _parts.Length == 1;

    /// <summary>Z = p/(rho R T).</summary>
    private double CompressibilityFactor => Pressure / (MolarDensity * PhysicalConstants.Gas * Temperature);

    /// <inheritdoc/>
    public override double this[Property property] => property switch
    {
        Property.Temperature => Temperature,
        Property.Pressure => Pressure,
        Property.MolarDensity => MolarDensity,
        Property.MassDensity => MassDensity,
        Property.MolarQuality => VapourQuality ?? throw NoQuality(),
        Property.MassQuality => MassQuality,
        Property.Phase => (double)Phase,
        Property.CompressibilityFactor => CompressibilityFactor,
        Property.ResidualHelmholtz => ResidualHelmholtz(),
        Property.ResidualMolarEnthalpy =>
            PhysicalConstants.Gas * Temperature * (ResidualInternalEnergy() + CompressibilityFactor - 1),
        Property.ResidualMolarEntropy => PhysicalConstants.Gas * (ResidualInternalEnergy() - ResidualHelmholtz()),
        Property.ResidualMolarGibbsEnergy =>
            PhysicalConstants.Gas * Temperature * (ResidualHelmholtz() + CompressibilityFactor - 1),
        Property.ResidualMolarInternalEnergy => PhysicalConstants.Gas * Temperature * ResidualInternalEnergy(),
        Property.ResidualMolarHelmholtzEnergy => PhysicalConstants.Gas * Temperature * ResidualHelmholtz(),
        Property.ResidualPressure => Pressure - MolarDensity * PhysicalConstants.Gas * Temperature,
        Property.MolarHeatOfVaporisationAtConstantTemperature =>
            HeatOfVaporisation.At(this, Property.Temperature, Property.ResidualMolarEnthalpy),
        Property.MolarHeatOfVaporisation when HeatOfVaporisation.IsPure(_model.Composition) =>
            this[Property.MolarHeatOfVaporisationAtConstantTemperature],
        _ when property.IsConstantOfFluid() => _model.Constant(property),
        Property.ResidualMassEnthalpy or Property.ResidualMassEntropy or Property.ResidualMassGibbsEnergy
            or Property.ResidualMassInternalEnergy or Property.ResidualMassHelmholtzEnergy
            or Property.MassHeatOfVaporisation or Property.MassHeatOfVaporisationAtConstantTemperature =>
            this[MolarBasis.Of(property, _model.MolarMass).Molar] / _model.MolarMass,
        _ => throw new PropertyNotAvailableException(
            $"PC-SAFT does not provide {property}. It has no properties of the ideal gas, so only differences from the ideal "
            + $"gas can be calculated, such as {Property.ResidualMolarEnthalpy}."),
    };

    /// <summary>Mass of the vapour divided by the mass of both phases.</summary>
    private double MassQuality
    {
        get
        {
            double quality = VapourQuality ?? throw NoQuality();
            return quality * MolarMassOf(_parts[1].Phase) / _model.MolarMass;
        }
    }

    /// <inheritdoc/>
    public override double FugacityOf(int component)
    {
        _model.ThrowIfNotComponent(component);

        // Liquid and vapour have the same fugacity. The larger phase is used, because it certainly contains the
        // component.
        Part part = _parts.MaxBy(candidate => candidate.Phase.Fractions[component]);
        return part.Phase.Fractions[component] * FugacityCoefficientIn(part.Phase, component) * Pressure;
    }

    /// <inheritdoc/>
    public override double FugacityCoefficientOf(int component)
    {
        _model.ThrowIfNotComponent(component);
        return IsUniform
            ? FugacityCoefficientIn(_parts[0].Phase, component)
            : throw new PropertyNotAvailableException(
                "Liquid and vapour have different fugacity coefficients. Ask one of the two phases instead.");
    }

    /// <inheritdoc/>
    public override double ChemicalPotentialOf(int component) => throw new PropertyNotAvailableException(
        "PC-SAFT does not provide chemical potentials, because it has no properties of the ideal gas. Fugacities can be "
        + "calculated instead.");

    private static PropertyNotAvailableException NoQuality() =>
        new("The state is a single phase, so it has no vapour quality.");

    private double FugacityCoefficientIn(UniformPhase phase, int component)
    {
        double ideal = Pressure / (PhysicalConstants.Gas * Temperature);
        double value = Math.Exp(phase.EscapingTendencyOf(component)) / ideal;
        return double.IsFinite(value) && Pressure > 0
            ? value
            : throw new PropertyNotAvailableException(
                $"There is no fugacity at {Pressure} Pa. The state cannot exist in reality.");
    }

    /// <summary>U_res/(n R T). The energies of liquid and vapour add up.</summary>
    private double ResidualInternalEnergy() => _parts.Sum(part => part.Share * -Temperature
        * _model.Equation.EnergyWithTemperature(Temperature, part.Phase.Density, part.Phase.Fractions).First);

    /// <summary>
    /// A_res/(n R T): the difference from the ideal gas with the same temperature, density and composition as liquid
    /// and vapour together. That gas has another entropy than two ideal gases with the densities and compositions of
    /// the phases.
    /// </summary>
    private double ResidualHelmholtz()
    {
        if (IsUniform)
        {
            return _parts[0].Phase.ResidualEnergy;
        }

        double energy = 0;
        foreach (Part part in _parts)
        {
            energy += part.Share * (part.Phase.ResidualEnergy + LogDensityOf(part.Phase.Fractions, part.Phase.Density));
        }

        return energy - LogDensityOf([.. _model.Composition], MolarDensity);
    }

    /// <summary>
    /// Returns the sum of x_i ln(x_i rho), the part of the ideal Helmholtz energy that depends on density and
    /// composition.
    /// </summary>
    private static double LogDensityOf(ReadOnlySpan<double> fractions, double density)
    {
        double sum = 0;
        foreach (double fraction in fractions)
        {
            sum += fraction > 0 ? fraction * Math.Log(fraction * density) : 0;
        }

        return sum;
    }

    private double MolarMassOf(UniformPhase phase)
    {
        double sum = 0;
        for (int i = 0; i < phase.Fractions.Length; i++)
        {
            sum += phase.Fractions[i] * _model.Parameters[i].MolarMass;
        }

        return sum;
    }

    private PcSaftState SaturatedState(UniformPhase phase, Phase name) =>
        new(_model.WithComposition(Composition.FromAmounts(phase.Fractions)), Pressure, phase, name);

    /// <summary>Describes a phase with all components of the model, also those that are absent.</summary>
    private Part PartOf(UniformPhase phase, double share)
    {
        bool isComplete = phase.Fractions.Length == _model.Parameters.Count;
        UniformPhase complete = isComplete ? phase : new UniformPhase(
            _model.Equation, phase.Temperature, phase.Density, _model.Expand(phase.Fractions));
        return new Part(complete, share);
    }

    /// <summary>A phase and its part of the whole amount.</summary>
    private readonly record struct Part(UniformPhase Phase, double Share);
}
