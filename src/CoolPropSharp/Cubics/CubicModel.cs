using System.Collections.Immutable;
using CoolPropSharp.Cubics;
using CoolPropSharp.Data;
using CoolPropSharp.IdealCurves;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp;

/// <summary>A fluid or a mixture that is described by a cubic equation of state.</summary>
/// <remarks>
/// <para>
/// These equations need only the critical point and the acentric factor of each fluid. They are less accurate than Helmholtz
/// energy equations, mainly for liquid densities, but they are fast and exist for many fluids.
/// </para>
/// <code>
/// CubicModel propane = CubicModel.Create(CubicEquation.PengRobinson, CubicFluid.Find("Propane"));
/// CubicState state = propane.StateAt(Property.Temperature, 300, Property.Pressure, 1e5);
/// </code>
/// <para>There are no equations for viscosity, thermal conductivity and surface tension.</para>
/// </remarks>
public sealed class CubicModel : MixtureModel
{
    private readonly MixtureOptions _options;
    private readonly HelmholtzMixture _mixture;

    /// <summary>The components that are really there. If there is only one, the fluid is a pure one.</summary>
    private readonly int[] _present;

    /// <summary>The first component that is really there and whose ideal gas has no heat capacity, or null.</summary>
    private readonly CubicFluid? _withoutIdealGas;

    private readonly Lazy<PureCubicSolver> _pureSolver;

    private CubicModel(CubicMixtureEquation equation, Composition composition, MixtureOptions options)
    {
        Equation = equation;
        _options = options;
        _mixture = new HelmholtzMixture(equation, composition, options);
        Fluids = [.. equation.Fluids.Select(fluid => fluid.Fluid)];
        Components = [.. Fluids.Select(fluid => fluid.Name)];

        _present = composition.PresentComponents();
        _withoutIdealGas = _present.Select(i => Fluids[i]).FirstOrDefault(fluid => !fluid.HasIdealGas);
        _pureSolver = new(() => new PureCubicSolver(equation.Among(_present)));
    }

    /// <summary>The constants of each component.</summary>
    public IReadOnlyList<CubicFluid> Fluids { get; }

    /// <inheritdoc/>
    public override IReadOnlyList<string> Components { get; }

    /// <inheritdoc/>
    public override Composition Composition => _mixture.Composition;

    /// <summary>The name of the fluid, or the components of a mixture with their mole fractions.</summary>
    public override string Name => Components.Count == 1 ? Components[0] : base.Name;

    /// <inheritdoc/>
    public override double MolarMass => AtComposition.Equation.MolarMass;

    /// <summary>The names of the first component. Data of a mixture as a whole do not exist.</summary>
    public override FluidDescription Description => new()
    {
        Name = Fluids[0].Name,
        Aliases = Fluids[0].Aliases,
        CasNumber = Fluids[0].CasNumber,
        IsPure = Components.Count == 1,
    };

    /// <summary>The equation for any composition of the components.</summary>
    internal CubicMixtureEquation Equation { get; }

    /// <summary>The equation for the composition of the model, ready to be evaluated.</summary>
    internal CubicAtComposition AtComposition => (CubicAtComposition)_mixture.AtComposition;

    /// <summary>The same equation and composition with everything that all kinds of mixtures have in common.</summary>
    internal HelmholtzMixture Mixture => _mixture;

    /// <summary>Whether there is only one component, or all others have a mole fraction of zero.</summary>
    internal bool IsPure => _present.Length == 1;

    /// <summary>Creates the model of a pure fluid.</summary>
    /// <param name="equation">The cubic equation.</param>
    /// <param name="fluid">The fluid, for example from <see cref="CubicFluid.Find"/>.</param>
    /// <param name="options">Settings, or null for the usual ones.</param>
    public static CubicModel Create(CubicEquation equation, CubicFluid fluid, MixtureOptions? options = null) =>
        Create(equation, [fluid], new Composition(1), options);

    /// <summary>Creates the model of a mixture of fluids that come with the library.</summary>
    /// <param name="equation">The cubic equation.</param>
    /// <param name="names">Name, alias or CAS number of each component, as for <see cref="CubicFluid.Find"/>.</param>
    /// <param name="composition">One mole fraction per component.</param>
    /// <param name="options">Settings, or null for the usual ones.</param>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    /// <exception cref="ArgumentException">The number of fractions is not the number of components.</exception>
    public static CubicModel Create(
        CubicEquation equation,
        IReadOnlyList<string> names,
        Composition composition,
        MixtureOptions? options = null) =>
        Create(equation, [.. names.Select(CubicFluid.Find)], composition, options);

    /// <summary>
    /// Creates the model of a mixture. All binary interaction parameters are zero at first, see <see cref="WithInteraction"/>.
    /// </summary>
    /// <param name="equation">The cubic equation.</param>
    /// <param name="fluids">The components.</param>
    /// <param name="composition">One mole fraction per component.</param>
    /// <param name="options">Settings, or null for the usual ones.</param>
    /// <exception cref="ArgumentException">
    /// The number of fractions is not the number of components, or a volume translation is too large.
    /// </exception>
    public static CubicModel Create(
        CubicEquation equation,
        IReadOnlyList<CubicFluid> fluids,
        Composition composition,
        MixtureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(fluids);
        ArgumentNullException.ThrowIfNull(composition);
        options ??= MixtureOptions.Default;
        var form = CubicForm.Of(equation);
        ImmutableArray<CubicComponent> components =
            [.. fluids.Select(fluid => new CubicComponent(fluid, form, options.UniversalGasConstant))];
        var mixing = new ClassicalMixing(components, new InteractionMatrix(components.Length));
        return new CubicModel(new CubicMixtureEquation(form, components, mixing, options), composition, options);
    }

    /// <summary>
    /// Creates a model with the volume-translated Peng-Robinson equation (VTPR), which calculates mixtures from the groups of
    /// atoms in their molecules.
    /// </summary>
    /// <param name="library">The parameters of the groups. The user has to provide them.</param>
    /// <param name="components">
    /// The components, for example from <see cref="UnifacLibrary.Find"/>. The original leaves the volume translation at zero
    /// until it is set, and so does this method.
    /// </param>
    /// <param name="composition">One mole fraction per component.</param>
    /// <param name="options">Settings, or null for the usual ones.</param>
    /// <exception cref="InvalidFluidDataException">
    /// The library has no parameters for the interaction between two groups.
    /// </exception>
    public static CubicModel CreateVtpr(
        UnifacLibrary library,
        IReadOnlyList<UnifacComponent> components,
        Composition composition,
        MixtureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(components);
        ArgumentNullException.ThrowIfNull(composition);
        options ??= MixtureOptions.Default;
        CubicForm form = CubicForm.PengRobinson;
        double gasConstant = options.UniversalGasConstant;
        ImmutableArray<CubicComponent> fluids =
            [.. components.Select(component => new CubicComponent(component.Fluid, form, gasConstant))];
        var mixing = new UnifacMixing(fluids, library, [.. components], gasConstant);
        return new CubicModel(new CubicMixtureEquation(form, fluids, mixing, options), composition, options);
    }

    /// <inheritdoc/>
    public override CubicModel WithComposition(Composition composition) => new(Equation, composition, _options);

    /// <inheritdoc/>
    public override CubicModel WithReferenceState(ReferenceState reference)
    {
        CaloricShift? change = reference.ShiftFor(this);
        CubicMixtureEquation equation = Equation;
        for (int i = 0; i < Fluids.Count; i++)
        {
            if (Fluids[i].IdealGas is { } gas)
            {
                CaloricShift shift = ComponentReference.ShiftOf(Fluids[i].MolarMass, gas.Shift, change, this);
                equation = equation.With(i, Fluids[i] with { IdealGas = gas with { Shift = shift } });
            }
        }

        return new CubicModel(equation, Composition, _options);
    }

    /// <summary>Returns the same model with other constants of one component, for example its volume translation.</summary>
    /// <param name="component">Index of the component.</param>
    /// <param name="fluid">The new constants.</param>
    public CubicModel WithFluid(int component, CubicFluid fluid)
    {
        ArgumentNullException.ThrowIfNull(fluid);
        ThrowIfNotComponent(component);
        return new CubicModel(Equation.With(component, fluid), Composition, _options);
    }

    /// <summary>Returns the binary interaction parameter k_ij of two components.</summary>
    /// <param name="i">Index of one component.</param>
    /// <param name="j">Index of the other one.</param>
    /// <exception cref="PropertyNotAvailableException">The model describes interactions by UNIFAC.</exception>
    public double InteractionBetween(int i, int j)
    {
        ThrowIfNotPair(i, j);
        return ClassicalMixing.Interactions[i, j];
    }

    /// <summary>
    /// Returns the same model with another binary interaction parameter k_ij = k_ji. It makes the attraction between two
    /// different molecules weaker by the factor 1 - k_ij.
    /// </summary>
    /// <param name="i">Index of one component.</param>
    /// <param name="j">Index of the other one.</param>
    /// <param name="value">The parameter, usually between -0.1 and 0.2.</param>
    /// <exception cref="PropertyNotAvailableException">The model describes interactions by UNIFAC.</exception>
    public CubicModel WithInteraction(int i, int j, double value)
    {
        ThrowIfNotPair(i, j);
        if (!double.IsFinite(value))
        {
            throw new ArgumentException("An interaction parameter must be a finite number.", nameof(value));
        }

        IMixingRule mixing = ClassicalMixing.With(ClassicalMixing.Interactions.With(i, j, value));
        return new CubicModel(Equation.With(mixing), Composition, _options);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// For a pure fluid, an imposed phase has an effect when temperature is given together with pressure, density, entropy or
    /// internal energy. All other pairs lead to a single state.
    /// </remarks>
    public override CubicState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null)
    {
        ThrowIfIdealGasIsNeeded(first);
        ThrowIfIdealGasIsNeeded(second);
        if (!IsPure)
        {
            return new CubicState(this, _mixture.Solve(first, firstValue, second, secondValue, imposedPhase));
        }

        FlashResult result = _pureSolver.Value.Solve(
            MolarInput.Create(first, firstValue, MolarMass),
            MolarInput.Create(second, secondValue, MolarMass),
            imposedPhase);
        BoilingMixture? boiling = result.Boiling is { } both
            ? new BoilingMixture(
                new MixturePhase(Composition, both.Phases.Liquid),
                new MixturePhase(Composition, both.Phases.Vapour),
                both.Quality)
            : null;
        return new CubicState(this, new MixtureFlashResult(
            new PhasePoint(result.Temperature, result.Pressure, result.Density), result.Phase, boiling));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The critical point of a pure fluid is that of the data. That of a mixture is searched, which takes much longer. The
    /// limits are only the bounds of searches, and the triple point is only a formal one: 0 K and a hundredth of the critical
    /// pressure, as in the original.
    /// </remarks>
    public override double Constant(Property property) => property switch
    {
        Property.MolarMass => MolarMass,
        Property.GasConstant => Equation.GasConstant,
        Property.AcentricFactor when IsPure => FluidOfPure.Fluid.AcentricFactor,

        Property.CriticalTemperature when IsPure => FluidOfPure.Fluid.CriticalTemperature,
        Property.CriticalPressure when IsPure => FluidOfPure.Fluid.CriticalPressure,
        Property.CriticalMolarDensity when IsPure => FluidOfPure.CriticalDensity,
        Property.CriticalMassDensity when IsPure => FluidOfPure.CriticalDensity * MolarMass,

        Property.TriplePointTemperature => 0,
        Property.TriplePointPressure or Property.MinimumPressure => AtComposition.Limits.MinimumPressure,
        _ => _mixture.Constant(property) ?? throw HelmholtzMixture.NotKnown(property, Name),
    };

    /// <inheritdoc/>
    public override IReadOnlyList<IdealCurvePoint> CalculateIdealCurve(IdealCurve curve) =>
        _mixture.CalculateIdealCurve(curve, IsPure
            ? point => IdealCurveRange.IsUniformIn(this, FluidOfPure.Fluid.CriticalTemperature, point)
            : null);

    /// <inheritdoc/>
    public override PhaseEnvelope CalculatePhaseEnvelope() => IsPure
        ? throw new PropertyNotAvailableException(
            "A pure fluid boils on a single curve and not in a region. Ask for states with a vapour quality.")
        : _mixture.CalculatePhaseEnvelope();

    /// <inheritdoc/>
    public override PhaseDiagram CalculatePhaseDiagram(Property property, double value) =>
        _mixture.CalculatePhaseDiagram(property, value);

    /// <inheritdoc/>
    public override IReadOnlyList<SpinodalPoint> CalculateSpinodal() => _mixture.CalculateSpinodal();

    /// <inheritdoc/>
    public override IReadOnlyList<CriticalPoint> FindCriticalPoints()
    {
        if (!IsPure)
        {
            return _mixture.FindCriticalPoints();
        }

        CubicComponent fluid = FluidOfPure;
        return [new CriticalPoint(
            fluid.Fluid.CriticalTemperature, fluid.Fluid.CriticalPressure, fluid.CriticalDensity, IsStable: true)];
    }

    /// <inheritdoc/>
    internal override FluidModel PureComponent(int component) => WithComposition(Composition.OfOne(component, Components.Count));

    /// <summary>Refuses a property that depends on the heat capacity of the ideal gas if that is not known.</summary>
    /// <exception cref="PropertyNotAvailableException">There is no equation for the ideal gas of a component.</exception>
    internal void ThrowIfIdealGasIsNeeded(Property property)
    {
        if (_withoutIdealGas is { } unknown && CaloricProperties.Contains(property))
        {
            throw new PropertyNotAvailableException(
                $"The property {property} needs the heat capacity of the ideal gas, which is not known for {unknown.Name}.");
        }
    }

    private ClassicalMixing ClassicalMixing => Equation.MixingRule as ClassicalMixing
        ?? throw new PropertyNotAvailableException(
            "This model has no binary interaction parameters. The interactions are those of the groups in its UNIFAC library.");

    private CubicComponent FluidOfPure => Equation.Fluids[_present[0]];
}
