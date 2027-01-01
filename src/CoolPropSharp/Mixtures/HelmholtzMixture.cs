using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.IdealCurves;
using CoolPropSharp.Mixtures.Dielectric;
using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.Mixtures.Equilibrium.Diagram;
using CoolPropSharp.Mixtures.SurfaceTension;
using CoolPropSharp.Mixtures.Transport;

namespace CoolPropSharp.Mixtures;

/// <summary>
/// An equation for the Helmholtz energy together with a composition: everything that all models of mixtures except
/// <see cref="PcSaftModel"/> have in common. Each keeps one and passes its work on to it.
/// </summary>
/// <remarks>
/// <see cref="MixtureSolver"/> finds the states and their phases. Only the cubic model of a pure fluid does not use it: there
/// the compositions of liquid and vapour are known, so <see cref="Cubics.PureCubicSolver"/> is simpler and faster.
/// </remarks>
internal sealed class HelmholtzMixture
{
    /// <summary>
    /// In mol/mol. What two different molecules contribute to the second virial coefficient is a difference of nearly equal numbers.
    /// With less than this of one component, rounding would reach the sixth digit.
    /// </summary>
    private const double SmallestFractionForUnlikePairs = 1e-8;

    private readonly IMixtureEquation _equation;
    private readonly MixtureOptions _options;

    /// <summary>Indices of the components that are present. The solver is not told about the others.</summary>
    private readonly int[] _present;

    private readonly Lazy<MixtureSolver> _solver;

    /// <param name="equation">The equation for any composition of the components.</param>
    /// <param name="composition">The composition. Fractions of zero are allowed.</param>
    /// <param name="options">Settings.</param>
    /// <param name="transport">How transport properties are calculated, or null when they are not known.</param>
    /// <param name="surfaceTension">The equation for the surface tension, or null when there is none.</param>
    /// <param name="dielectricConstant">The equation for the dielectric constant, or null when there is none.</param>
    public HelmholtzMixture(
        IMixtureEquation equation,
        Composition composition,
        MixtureOptions options,
        IMixtureTransport? transport = null,
        MixtureSurfaceTension? surfaceTension = null,
        MixtureDielectricConstant? dielectricConstant = null)
    {
        _equation = equation;
        _options = options;
        AtComposition = equation.At(composition);
        Transport = transport;
        SurfaceTension = surfaceTension;
        DielectricConstant = dielectricConstant;
        _present = composition.PresentComponents();
        _solver = new Lazy<MixtureSolver>(CreateSolver);
    }

    /// <summary>All components, also the absent ones.</summary>
    public ImmutableArray<MixtureComponent> Components => _equation.Components;

    /// <summary>The equation for the composition.</summary>
    public IMixtureAtComposition AtComposition { get; }

    public Composition Composition => AtComposition.Composition;

    /// <summary>An ordinary equation of state, as if the mixture were one fluid.</summary>
    public EquationOfState Equation => AtComposition.Equation;

    /// <summary>How transport properties are calculated, or null when they are not known.</summary>
    public IMixtureTransport? Transport { get; }

    /// <summary>The equation for the surface tension, or null when there is none.</summary>
    public MixtureSurfaceTension? SurfaceTension { get; }

    /// <summary>The equation for the dielectric constant, or null when there is none.</summary>
    public MixtureDielectricConstant? DielectricConstant { get; }

    /// <summary>Whether states outside of the range of the equation are refused.</summary>
    public bool ChecksLimits => _options.CheckLimits;

    /// <summary>The same equation with another composition.</summary>
    public HelmholtzMixture With(Composition composition) =>
        new(_equation, composition, _options, Transport, SurfaceTension, DielectricConstant);

    /// <summary>Finds the state from two known properties. See <see cref="FluidModel.StateAt"/>.</summary>
    public MixtureFlashResult Solve(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase)
    {
        MixtureFlashResult result = IncludeAbsentComponents(
            _solver.Value.Solve(first, firstValue, second, secondValue, imposedPhase));
        ThrowIfOutOfRange(result.Overall.Temperature);
        return result;
    }

    /// <summary>All critical points, stable and unstable.</summary>
    public IReadOnlyList<CriticalPoint> FindCriticalPoints() => _solver.Value.FindCriticalPoints();

    public PhaseEnvelope CalculatePhaseEnvelope() => _solver.Value.CalculatePhaseEnvelope();

    /// <summary>See <see cref="MixtureModel.CalculatePhaseDiagram"/>. The composition of this mixture has no influence.</summary>
    public PhaseDiagram CalculatePhaseDiagram(Property property, double value) => _equation.Components.Length == 2
        ? new PhaseDiagramBuilder(_equation, KnownCondition.Of(property, value), ChecksLimits).Build()
        : throw new PropertyNotAvailableException(
            $"A phase diagram over the composition needs a mixture of two components, but the model has {_equation.Components.Length}.");

    public IReadOnlyList<SpinodalPoint> CalculateSpinodal() => _solver.Value.CalculateSpinodal();

    /// <summary>See <see cref="FluidModel.CalculateIdealCurve"/>.</summary>
    /// <param name="curve">Which curve.</param>
    /// <param name="isUniform">
    /// Whether a fluid is stable as a single phase at a point. It is only needed for a pure fluid.
    /// </param>
    public IReadOnlyList<IdealCurvePoint> CalculateIdealCurve(
        IdealCurve curve, Func<IdealCurvePoint, bool>? isUniform = null)
    {
        var range = new IdealCurveRange
        {
            CriticalTemperature = _present.Max(i => _equation.Components[i].CriticalTemperature),
            CriticalPressure = _present.Max(i => _equation.Components[i].CriticalPressure),
            MinimumTemperature = AtComposition.Limits.MinimumTemperature,
            MaximumDensity = AtComposition.HighestPossibleDensity,
            IsUniform = isUniform ?? IsUniformAt,
        };
        return new IdealCurveTracer(Equation, range, curve).Trace();
    }

    /// <summary>
    /// Whether the mixture is uniform. The stable state for the temperature and the pressure is found for this, and compared.
    /// </summary>
    /// <remarks>
    /// This is necessary at every temperature. Water does not mix with hydrogen or methane at high pressure, even above its
    /// critical temperature.
    /// </remarks>
    private bool IsUniformAt(IdealCurvePoint point) => IdealCurveRange.IsPossible(() =>
    {
        const double Tolerance = 1e-6;
        MixtureFlashResult stable = _solver.Value.Solve(
            Property.Temperature, point.Temperature, Property.Pressure, point.Pressure, imposedPhase: null);
        return stable.Boiling is null && Math.Abs(stable.Overall.Density / point.MolarDensity - 1) < Tolerance;
    });

    /// <summary>See <see cref="MixtureState.TangentPlaneDistance"/>.</summary>
    /// <param name="present">The mixture, or one phase of it, which has the same fugacities as the other.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="other">Composition of the phase that forms.</param>
    public double TangentPlaneDistance(
        PartialProperties present, double temperature, double pressure, Composition other)
    {
        IMixtureAtComposition mixture = _equation.At(other);
        double density = new Isotherm(mixture, temperature).StableDensityAt(pressure);
        var formed = new PartialProperties(mixture, temperature, density);
        return Enumerable.Range(0, other.Count)
            .Where(i => other[i] > 0)
            .Sum(i => other[i] * (formed.LogFugacity(i) - present.LogFugacity(i)));
    }

    /// <summary>See <see cref="Property.CrossSecondVirialCoefficient"/>.</summary>
    /// <param name="temperature">In K.</param>
    /// <returns>B12 in m³/mol.</returns>
    /// <exception cref="PropertyNotAvailableException">
    /// The mixture does not consist of exactly two components, or it contains only a trace of one.
    /// </exception>
    public double CrossSecondVirialCoefficientAt(double temperature)
    {
        if (_present is not [int first, int second])
        {
            throw new PropertyNotAvailableException(
                $"The second virial coefficient of two different molecules is only defined for a mixture of two components, but this "
                + $"one has {_present.Length}.");
        }

        double SecondOf(IMixtureAtComposition mixture) => mixture.Equation.VirialCoefficientsAt(temperature).Second;
        double SecondOfPure(int component) => SecondOf(_equation.At(Composition.OfOne(component, Composition.Count)));

        (double x1, double x2) = (Composition[first], Composition[second]);
        double smallest = Math.Min(x1, x2);
        if (smallest < SmallestFractionForUnlikePairs)
        {
            throw new PropertyNotAvailableException(
                $"The second virial coefficient of two different molecules cannot be calculated from a trace of {smallest} mol/mol. At "
                + $"least {SmallestFractionForUnlikePairs} mol/mol is needed.");
        }

        double ofUnlikePairs = SecondOf(AtComposition) - x1 * x1 * SecondOfPure(first) - x2 * x2 * SecondOfPure(second);
        return ofUnlikePairs / (2 * x1 * x2);
    }

    /// <summary>A value that depends on the composition only, or null when there is none.</summary>
    /// <remarks>
    /// The triple point is the average over the components, as in the original. This is a rough estimate: a mixture can be liquid
    /// far below it.
    /// </remarks>
    public double? Constant(Property property) => property switch
    {
        Property.MolarMass => Equation.MolarMass,
        Property.GasConstant => Equation.GasConstant,
        Property.ReducingTemperature => Equation.ReducingTemperature,
        Property.ReducingMolarDensity => Equation.ReducingDensity,
        Property.ReducingMassDensity => Equation.ReducingDensity * Equation.MolarMass,
        Property.CriticalTemperature => CriticalPointOfVapour().Temperature,
        Property.CriticalPressure => CriticalPointOfVapour().Pressure,
        Property.CriticalMolarDensity => CriticalPointOfVapour().MolarDensity,
        Property.CriticalMassDensity => CriticalPointOfVapour().MolarDensity * Equation.MolarMass,
        Property.TriplePointTemperature => AverageOrNull(component => component.TripleTemperature),
        Property.TriplePointPressure or Property.MinimumPressure =>
            AverageOrNull(component => component.TriplePressure),
        Property.MinimumTemperature => AtComposition.Limits.MinimumTemperature,
        Property.MaximumTemperature => AtComposition.Limits.MaximumTemperature,
        Property.MaximumPressure => AtComposition.Limits.MaximumPressure,
        _ => null,
    };

    /// <summary>The error for a constant that is not known.</summary>
    public static PropertyNotAvailableException NotKnown(Property property, string name) => new(
        property.IsConstantOfFluid()
            ? $"The constant {property} is not known for the mixture {name}."
            : $"The property {property} is not a constant. It depends on the state.");

    private MixtureSolver CreateSolver() => _present.Length == Composition.Count
        ? new MixtureSolver(_equation, Composition, _options)
        : new MixtureSolver(
            _equation.Among(_present),
            Composition.FromAmounts([.. _present.Select(i => Composition[i])]),
            _options);

    /// <summary>Gives the phases of a result all components again.</summary>
    private MixtureFlashResult IncludeAbsentComponents(MixtureFlashResult result)
    {
        return result.Boiling is { } boiling && _present.Length < Composition.Count
            ? result with
            {
                Boiling = boiling with { Liquid = Complete(boiling.Liquid), Vapour = Complete(boiling.Vapour) },
            }
            : result;

        MixturePhase Complete(MixturePhase phase)
        {
            var fractions = new double[Composition.Count];
            for (int i = 0; i < _present.Length; i++)
            {
                fractions[_present[i]] = phase.Composition[i];
            }

            return phase with { Composition = new Composition(fractions) };
        }
    }

    private void ThrowIfOutOfRange(double temperature)
    {
        // The limits are averages of equal numbers, which can lose their last digit.
        const double Rounding = 1e-14;
        MixtureLimits limits = AtComposition.Limits;
        bool isInside = temperature >= limits.MinimumTemperature * (1 - Rounding)
            && temperature <= limits.MaximumTemperature * (1 + Rounding);
        if (_options.CheckLimits && limits.IsTemperatureEnforced && !isInside)
        {
            throw new OutOfRangeException(
                $"The equations are valid from {limits.MinimumTemperature} K to {limits.MaximumTemperature} K, but the "
                + $"temperature is {temperature} K.");
        }
    }

    /// <summary>
    /// The critical point at which liquid and vapour become identical. The critical points come in the order of the spinodal,
    /// which begins at the limit of the gas. So it is the first one that is stable. At others, which can follow at a higher
    /// density, two liquids become identical.
    /// </summary>
    private CriticalPoint CriticalPointOfVapour()
    {
        CriticalPoint[] stable = [.. FindCriticalPoints().Where(point => point.IsStable)];
        return stable.Length > 0
            ? stable[0]
            : throw new PropertyNotAvailableException(
                $"The mixture has no stable critical point. "
                + $"{nameof(MixtureModel)}.{nameof(MixtureModel.FindCriticalPoints)} returns those that are not stable.");
    }

    private double? AverageOrNull(Func<MixtureComponent, double?> valueOf) =>
        _equation.Components.All(component => valueOf(component) is not null)
            ? Composition.Average(i => valueOf(_equation.Components[i])!.Value)
            : null;
}
