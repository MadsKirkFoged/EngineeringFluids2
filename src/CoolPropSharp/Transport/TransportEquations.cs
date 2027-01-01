using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Transport.CorrespondingStates;

namespace CoolPropSharp.Transport;

/// <summary>Finds a reference fluid for the method of corresponding states.</summary>
/// <param name="name">Name of the fluid.</param>
/// <param name="models">Its models of viscosity and conductivity, or null for those of its data file.</param>
internal delegate TransportEquations ReferenceFluidFinder(string name, TransportData? models);

/// <summary>The viscosity and conductivity models of one fluid.</summary>
/// <remarks>
/// A model is created when it is used for the first time, because many calculations do not need it. A mistake in the
/// formulas of a fluid added by the user is therefore reported then.
/// </remarks>
internal sealed class TransportEquations
{
    private readonly Lazy<TransportModel> _viscosity;
    private readonly Lazy<TransportModel> _conductivity;

    private readonly ModelChoice _choice;
    private readonly ReferenceFluidFinder _findFluid;
    private readonly DiluteGasEstimate _estimate;

    /// <param name="choice">The coefficients.</param>
    /// <param name="fluid">The fluid.</param>
    /// <param name="findFluid">Finds another fluid. Some models need a reference fluid.</param>
    /// <param name="estimate">When to use a simple rule for dilute gases.</param>
    public TransportEquations(
        ModelChoice choice, TransportFluid fluid, ReferenceFluidFinder findFluid, DiluteGasEstimate estimate)
    {
        _choice = choice;
        Fluid = fluid;
        _findFluid = findFluid;
        _estimate = estimate;
        _viscosity = new(() => CreateViscosity(_choice.ForViscosity ?? throw NotAvailable("viscosity")));
        _conductivity = new(
            () => CreateConductivity(_choice.ForConductivity ?? throw NotAvailable("thermal conductivity")));
    }

    /// <summary>The fluid the models belong to.</summary>
    public TransportFluid Fluid { get; }

    /// <summary>The viscosity in Pa·s.</summary>
    /// <exception cref="PropertyNotAvailableException">There is no model for this fluid.</exception>
    /// <exception cref="InvalidFluidDataException">The data of the model are not correct.</exception>
    public TransportModel Viscosity => _viscosity.Value;

    /// <summary>The thermal conductivity in W/(m·K).</summary>
    /// <inheritdoc cref="Viscosity" path="/exception"/>
    public TransportModel Conductivity => _conductivity.Value;

    /// <summary>The coefficients of the viscosity in use, or null when there are none.</summary>
    public ViscosityData? ViscosityData => _choice.ForViscosity?.Viscosity;

    /// <summary>The coefficients of the thermal conductivity in use, or null when there are none.</summary>
    public ConductivityData? ConductivityData => _choice.ForConductivity?.Conductivity;

    /// <summary>
    /// Whether some values in dilute gases are estimates, which depend on <see cref="DiluteGasEstimate"/>.
    /// </summary>
    public bool HaveEstimates =>
        ViscosityData is CorrespondingStatesViscosityData { BlendsGasRule: false }
        || ConductivityData is CorrespondingStatesConductivityData { BlendsGasRule: false };

    /// <summary>
    /// Whether there may be states whose viscosity is refused, although the equation of state covers them. The conductivity is
    /// refused there, too, as far as it depends on the viscosity.
    /// </summary>
    public bool MayBeIncomplete => ViscosityData is CorrespondingStatesViscosityData { BlendsGasRule: true };

    /// <summary>Returns the viscosity of a state in Pa·s.</summary>
    /// <exception cref="OutOfRangeException">An added model gives a value that is not positive.</exception>
    /// <inheritdoc cref="Viscosity" path="/exception"/>
    public double ViscosityOf(TransportState state)
    {
        double value = state.Viscosity;
        return value > 0 || !_choice.IsAdded(_choice.ForViscosity) ? value : throw Meaningless("viscosity", value, state);
    }

    /// <summary>Returns the thermal conductivity of a state in W/(m·K).</summary>
    /// <inheritdoc cref="ViscosityOf" path="/exception"/>
    public double ConductivityOf(TransportState state)
    {
        double value = Conductivity.At(state);
        return value > 0 || !_choice.IsAdded(_choice.ForConductivity)
            ? value
            : throw Meaningless("thermal conductivity", value, state);
    }

    /// <summary>Returns the state of the fluid when it fills its volume uniformly.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    public TransportState StateAt(double temperature, double density)
    {
        HomogeneousState uniform = Fluid.Equation.At(temperature, density);
        return new TransportState(this, uniform, uniform.Pressure);
    }

    private TransportModel CreateViscosity(TransportData data) =>
        new ViscosityFactory(Fluid, MoleculeOf(data), _findFluid, _estimate).Create(data.Viscosity!);

    /// <summary>
    /// Some correlations of the conductivity contain the viscosity of the dilute gas. It has to be the one that they were fitted
    /// with, from the same data, even when the viscosity itself comes from a newer publication.
    /// </summary>
    private TransportModel CreateConductivity(TransportData data)
    {
        Lazy<TransportModel> viscosity = data.Viscosity is null || ReferenceEquals(data, _choice.ForViscosity)
            ? _viscosity
            : new Lazy<TransportModel>(() => CreateViscosity(data));
        return new ConductivityFactory(Fluid, MoleculeOf(data), viscosity, _findFluid, _estimate)
            .Create(data.Conductivity!);
    }

    private Molecule MoleculeOf(TransportData data) => Molecule.Create(data.LennardJones, Fluid.Equation);

    /// <summary>
    /// Correlations give any number where the fluid does not exist, for example at the density of a solid. The models of CoolProp
    /// return it, as the original does.
    /// </summary>
    private OutOfRangeException Meaningless(string property, double value, TransportState state) => new(
        $"The model for the {property} of {Fluid.Name} gives {value} at {state.Temperature} K and {state.MolarDensity} mol/m³. "
        + $"This state is outside its range.");

    private PropertyNotAvailableException NotAvailable(string property) =>
        new($"There is no {property} model for {Fluid.Name}.");
}
