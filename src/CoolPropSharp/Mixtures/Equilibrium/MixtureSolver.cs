using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// The one entry to all calculations of phase equilibria. Each kind of mixture model creates one for its equation and passes
/// its public methods on.
/// </summary>
/// <param name="equation">The equation of the components.</param>
/// <param name="composition">The composition of the whole mixture. No fraction may be zero.</param>
/// <param name="options">Settings.</param>
internal sealed class MixtureSolver(IMixtureEquation equation, Composition composition, MixtureOptions options)
{
    /// <summary>All states share it, because finding its range of temperatures takes about as long as finding a state.</summary>
    private readonly Lazy<UniformFlash> _uniform = new(() => UniformFlash.Create(equation, composition));

    /// <summary>The equation for the composition of the whole mixture.</summary>
    public IMixtureAtComposition Mixture { get; } = equation.At(composition);

    public MixtureOptions Options => options;

    /// <summary>Finds the state from two known properties. The parameters are those of <see cref="FluidModel.StateAt"/>.</summary>
    /// <remarks>
    /// The result has the properties that were asked for, its phases are in equilibrium, and their amounts add up. If no such
    /// state is found, an exception says so. The stability is not tested if gas or liquid is imposed. Together with a vapour
    /// quality, an imposed phase adds nothing and is ignored.
    /// </remarks>
    /// <exception cref="UnsupportedInputException">A mixture cannot start from these two properties.</exception>
    /// <exception cref="OutOfRangeException">The state is outside the range of the equations.</exception>
    /// <exception cref="SolutionNotFoundException">No state with these properties could be found.</exception>
    public MixtureFlashResult Solve(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase)
    {
        (KnownProperty a, KnownProperty b) = KnownProperty.Sort(
            CreateInput(first, firstValue), CreateInput(second, secondValue));
        return IsQuality(a) || IsQuality(b) || imposedPhase is null ? Solve(a, b).ToResult()
            : imposedPhase == Phase.TwoPhase ? SolveForTwoPhases(a, b)
            : SolveForPhase(a, b, imposedPhase.Value);
    }

    /// <inheritdoc cref="MixtureModel.CalculatePhaseEnvelope"/>
    public PhaseEnvelope CalculatePhaseEnvelope() =>
        new EnvelopeBuilder(equation, composition, options.EnvelopeStartingPressure).Build();

    /// <inheritdoc cref="MixtureModel.FindCriticalPoints"/>
    public IReadOnlyList<CriticalPoint> FindCriticalPoints() =>
        new CriticalPointSearch(equation, composition, options).FindAll();

    /// <inheritdoc cref="MixtureModel.CalculateSpinodal"/>
    public IReadOnlyList<SpinodalPoint> CalculateSpinodal() =>
    [
        .. new Spinodal(Mixture).Follow().Select(
            point => new SpinodalPoint(point.Temperature, point.Pressure, point.Density)),
    ];

    private StableState Solve(KnownProperty a, KnownProperty b) =>
        (DirectFlash.IsUnambiguous(a.Property, b.Property)
            ? new DirectFlash(equation, composition, _uniform.Value).TryFind(a, b)
            : null)
        ?? SearchThoroughly(a, b);

    /// <summary>
    /// Finds the state with the search that is made for the two properties. These searches also find states that are hard to reach.
    /// </summary>
    /// <param name="a">The one of the two properties that comes first in <see cref="KnownProperty.Sort"/>.</param>
    /// <param name="b">The other one.</param>
    public StableState SearchThoroughly(KnownProperty a, KnownProperty b) => (a.Property, b.Property) switch
    {
        (Property.Temperature, Property.Pressure) =>
            new PhaseEquilibrium(equation, composition).Find(a.Value, b.Value),

        (Property.Temperature, Property.MolarQuality) =>
            new StableState(new QualityFlash(equation, composition).AtTemperature(a.Value, b.Value)),
        (Property.Pressure, Property.MolarQuality) =>
            new StableState(new QualityFlash(equation, composition).AtPressure(a.Value, b.Value)),
        (_, Property.MassQuality) when b.Value is 0 or 1 =>
            Solve(a, b with { Property = Property.MolarQuality }),
        (Property.MassQuality, _) when a.Value is 0 or 1 =>
            Solve(a with { Property = Property.MolarQuality }, b),
        (Property.Temperature, Property.MassQuality) =>
            new PropertyFlash(equation, composition, _uniform.Value).AtTemperatureWithEveryEffort(a.Value, b.Property, b.Value),
        (Property.Pressure, Property.MassQuality) =>
            new PropertyFlash(equation, composition, _uniform.Value).AtPressure(a.Value, b.Property, b.Value),

        (Property.Temperature, _) when b.IsMolarEnergy || b.Property == Property.MolarDensity =>
            new PropertyFlash(equation, composition, _uniform.Value).AtTemperatureWithEveryEffort(a.Value, b.Property, b.Value),
        (Property.Pressure, _) when b.IsMolarEnergy || b.Property == Property.MolarDensity =>
            new PropertyFlash(equation, composition, _uniform.Value).AtPressure(a.Value, b.Property, b.Value),
        (Property.MolarQuality or Property.MassQuality, _) when b.IsMolarEnergy || b.Property == Property.MolarDensity =>
            new SaturatedStateFlash(equation, composition).Find(a, b.Property, b.Value),

        (Property.MolarDensity or Property.MolarEntropy, _) when b.IsMolarEnergy && a.Property != b.Property =>
            new TwoPropertyFlash(equation, composition, _uniform.Value).Find(a.Property, a.Value, b.Property, b.Value),
        (Property.MolarEnthalpy, Property.MolarEntropy) =>
            new TwoPropertyFlash(equation, composition, _uniform.Value).Find(b.Property, b.Value, a.Property, a.Value),
        (Property.MolarEnthalpy, Property.MolarInternalEnergy) =>
            new EnthalpyInternalEnergyFlash(equation, composition, _uniform.Value).Find(a.Value, b.Value),

        _ => throw NotSupported(a.Property, b.Property),
    };

    private static bool IsQuality(KnownProperty known) => known.Property is Property.MolarQuality or Property.MassQuality;

    private MixtureFlashResult SolveForTwoPhases(KnownProperty a, KnownProperty b) =>
        (a.Property, b.Property) is (Property.MolarEnthalpy, Property.MolarInternalEnergy)
            ? new EnthalpyInternalEnergyFlash(equation, composition, _uniform.Value).FindTwoPhases(a.Value, b.Value).ToResult()
        : Solve(a, b) is { Pair: not null } boiling
            ? boiling.ToResult()
            : throw new OutOfRangeException(
                $"The phase was imposed as two-phase, but the mixture is uniform with {a.Property} = {a.Value} and "
                + $"{b.Property} = {b.Value}.");

    /// <summary>Calculates a uniform state without asking whether the mixture would rather split.</summary>
    private MixtureFlashResult SolveForPhase(KnownProperty a, KnownProperty b, Phase phase)
    {
        UniformFlash flash = _uniform.Value;
        PhasePoint? point = (a.Property, b.Property) switch
        {
            (Property.Temperature, Property.Pressure) =>
                new PhasePoint(a.Value, b.Value, new Isotherm(Mixture, a.Value).DensityAt(b.Value, phase)),
            (Property.Temperature, Property.MolarDensity) => AtDensity(a.Value, b.Value),
            (Property.Temperature, _) when b.IsMolarEnergy =>
                (flash.AtTemperature(a.Value, b.Property, b.Value).FirstOrDefault(IsWanted)
                    ?? flash.AllAtTemperature(a.Value, b.Property, b.Value).FirstOrDefault(IsWanted))?.Point,
            (Property.Pressure, _) when b.IsMolarEnergy || b.Property == Property.MolarDensity =>
                flash.AtPressure(a.Value, b.Property, b.Value, phase)?.Point,
            (Property.MolarDensity, _) when b.IsMolarEnergy =>
                flash.WithoutTemperature(a.Property, a.Value, b.Property, b.Value)?.Point,
            (Property.MolarEntropy, Property.MolarInternalEnergy) =>
                SelectOne(flash.WithEntropyAndInternalEnergy(a.Value, b.Value).Where(IsWanted), phase)?.Point,
            (Property.MolarEnthalpy, Property.MolarEntropy) =>
                FindFromEntropyAndEnthalpy(b.Value, a.Value)?.Point,
            (Property.MolarEnthalpy, Property.MolarInternalEnergy) =>
                new EnthalpyInternalEnergyFlash(equation, composition, flash)
                    .FindUniform(a.Value, b.Value, phase, IsWanted).Point,
            _ => throw NotSupported(a.Property, b.Property, " together with a phase"),
        };
        if (point is { } found)
        {
            return new MixtureFlashResult(found, phase);
        }

        string limit = (a.Property, b.Property) is (Property.MolarEntropy, Property.MolarInternalEnergy)
            ? InvariantText.Of($" up to {Mixture.Limits.MaximumPressure:G8} Pa, where the search ends")
            : "";
        throw new SolutionNotFoundException(
            $"No state of the phase {phase} with {a.Property} = {a.Value} and {b.Property} = {b.Value} was found{limit}.");

        // One entropy and temperature can belong to several densities. The fast search takes any of them, and can end where the
        // mixture is not even able to exist.
        UniformPhase? FindFromEntropyAndEnthalpy(double entropy, double enthalpy) =>
            flash.WithoutTemperature(Property.MolarEntropy, entropy, Property.MolarEnthalpy, enthalpy) is { } fast
            && flash.IsPossible(fast) && IsWanted(fast)
                ? fast
                : flash.WithEntropyAndEnthalpy(entropy, enthalpy).FirstOrDefault(IsWanted);

        bool IsWanted(UniformPhase candidate) => IsOfPhase(candidate, phase);
    }

    /// <summary>
    /// Whether a state is what an imposed phase asks for: its temperature and pressure must give it again for this phase. The
    /// density alone does not tell, because a gas above its critical temperature can be as dense as a liquid. The names of
    /// supercritical phases allow gas and liquid, but not the states between them, which mean nothing.
    /// </summary>
    private bool IsOfPhase(UniformPhase candidate, Phase phase)
    {
        const double Accuracy = 1e-6;
        double pressure = candidate.Point.Pressure;
        var isotherm = new Isotherm(Mixture, candidate.Point.Temperature);
        return phase switch
        {
            Phase.Gas => isotherm.GasDensityAt(pressure) is { } gas ? IsSame(gas) : isotherm.IsGas(candidate.Density),
            Phase.Liquid => IsLiquid(),
            _ => isotherm.IsGas(candidate.Density) || IsLiquid(),
        };

        bool IsLiquid() => isotherm.LiquidDensityAt(pressure) is { } liquid && IsSame(liquid);

        bool IsSame(double density) => Math.Abs(density / candidate.Density - 1) < Accuracy;
    }

    /// <summary>Returns the densest liquid, or the thinnest state of another phase.</summary>
    /// <param name="found">States of the imposed phase in the order of their densities.</param>
    /// <param name="phase">The imposed phase.</param>
    private static UniformPhase? SelectOne(IEnumerable<UniformPhase> found, Phase phase) =>
        phase is Phase.Liquid or Phase.SupercriticalLiquid ? found.LastOrDefault() : found.FirstOrDefault();

    private PhasePoint AtDensity(double temperature, double density) =>
        Mixture.Equation.PressureAt(temperature, density).Pressure is var pressure && double.IsFinite(pressure)
            ? new PhasePoint(temperature, pressure, density)
            : throw new OutOfRangeException(
                $"The equation of state gives no pressure at {temperature} K and {density} mol/m³. The density is too high, or the state is "
                + $"far outside of the range of the equation.");

    /// <summary>
    /// Converts an input to molar units. The mass quality stays as it is: it depends on the molar masses of the phases, which
    /// are not known yet.
    /// </summary>
    private KnownProperty CreateInput(Property property, double value)
    {
        KnownProperty input = MolarInput.Create(property, value, Mixture.Equation.MolarMass);
        return property == Property.MassQuality ? input with { Property = property } : input;
    }

    private static UnsupportedInputException NotSupported(Property first, Property second, string circumstances = "") => new(
        $"The state of a mixture cannot be calculated from {first} and {second}{circumstances}. Possible are any two different "
        + $"ones of temperature, pressure, density, enthalpy, entropy, internal energy and one vapour quality.");
}
