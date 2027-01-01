using CoolPropSharp.PcSaft;
using CoolPropSharp.PcSaft.Equilibrium;

namespace CoolPropSharp;

/// <summary>
/// The equation of state PC-SAFT (perturbed-chain statistical associating fluid theory) for a pure substance, a mixture
/// or a solution of salts in water.
/// </summary>
/// <remarks>
/// <para>
/// PC-SAFT needs only a few parameters per substance, and at most two more per pair, so it covers substances and
/// mixtures for which there is no accurate equation. It has no heat capacity of the ideal gas. Therefore enthalpy,
/// entropy and Gibbs energy are only available as differences from those of the ideal gas.
/// </para>
/// <para>
/// Published by J. Gross and G. Sadowski, Ind. Eng. Chem. Res. 40 (2001) 1244. Each class in <c>PcSaft/Contributions</c>
/// names the publication of the effect that it describes.
/// </para>
/// </remarks>
public sealed class PcSaftModel : MixtureModel
{
    private readonly PcSaftComponent[] _components;
    private readonly PcSaftInteraction[,] _interactions;
    private readonly int[] _present;
    private readonly PcSaftEquation _equationOfPresent;
    private readonly IFlash _flash;

    private PcSaftModel(PcSaftComponent[] components, PcSaftInteraction[,] interactions, Composition composition)
    {
        ThrowIfImpossible(components, composition);
        _components = components;
        _interactions = interactions;
        Composition = composition;
        Components = [.. components.Select(component => component.Name)];
        MolarMass = composition.Average(i => components[i].MolarMass);
        Equation = new PcSaftEquation(components, interactions);

        // Absent substances have no influence on the phases, but they would disturb the search for them.
        _present = composition.PresentComponents();
        _equationOfPresent = CreateEquation([.. _present.Select(i => components[i])]);
        _flash = _present.Length == 1
            ? new PureFlash(_equationOfPresent)
            : new MixtureFlash(_equationOfPresent, [.. _present.Select(i => composition[i])]);
    }

    /// <inheritdoc/>
    public override IReadOnlyList<string> Components { get; }

    /// <inheritdoc/>
    public override Composition Composition { get; }

    /// <summary>
    /// The substance, or the components with their mole fractions, for example "METHANE[0.9]&amp;ETHANE[0.1]".
    /// </summary>
    public override string Name => IsPure ? Components[0] : base.Name;

    /// <inheritdoc/>
    public override double MolarMass { get; }

    /// <summary>The names of the first component. Data of a mixture as a whole do not exist.</summary>
    public override FluidDescription Description => new()
    {
        Name = _components[0].Name,
        Aliases = _components[0].Aliases,
        CasNumber = _components[0].CasNumber,
        IsPure = IsPure,
        References = new FluidReferences { EquationOfState = _components[0].Reference },
    };

    /// <summary>The parameters of each component.</summary>
    public IReadOnlyList<PcSaftComponent> Parameters => _components;

    internal PcSaftEquation Equation { get; }

    private bool IsPure => _components.Length == 1;

    /// <summary>Creates the model of a pure substance.</summary>
    /// <param name="name">
    /// Name, alias or CAS number, for example "METHANE". <see cref="PcSaftComponent.All"/> lists them.
    /// </param>
    /// <exception cref="UnknownFluidException">There are no parameters for the substance.</exception>
    public static PcSaftModel Create(string name) => Create([name], new Composition(1));

    /// <summary>Creates the model of a mixture.</summary>
    /// <param name="names">Names, aliases or CAS numbers of the components.</param>
    /// <param name="composition">The mole fraction of each component.</param>
    /// <exception cref="UnknownFluidException">
    /// There are no parameters for a component or for a pair of them, or a component is named twice.
    /// </exception>
    /// <exception cref="ArgumentException">The numbers of names and fractions differ.</exception>
    public static PcSaftModel Create(IReadOnlyList<string> names, Composition composition) =>
        Create(PcSaftLibrary.Shipped, names, composition);

    /// <summary>Creates a model with parameters of your own.</summary>
    /// <param name="components">The substances. <see cref="PcSaftComponent.Find"/> returns those of the library.</param>
    /// <param name="composition">
    /// The mole fraction of each component. In a real solution the charges of all ions add up to zero. This is not checked.
    /// </param>
    /// <param name="interactions">
    /// The interaction of pairs, by the indices of both components in any order. Pairs that are not listed are looked up in the
    /// library.
    /// </param>
    /// <exception cref="UnknownFluidException">
    /// There is no parameter for a pair, or a component occurs twice.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The numbers of components and fractions differ, a parameter of a substance is impossible, or an interaction does not belong
    /// to two components or is given twice.
    /// </exception>
    public static PcSaftModel Create(
        IReadOnlyList<PcSaftComponent> components,
        Composition composition,
        IReadOnlyDictionary<(int First, int Second), PcSaftInteraction>? interactions = null) =>
        Create(PcSaftLibrary.Shipped, [.. components], composition, interactions);

    /// <summary>Creates a model with the substances and pairs of a certain library.</summary>
    internal static PcSaftModel Create(PcSaftLibrary library, IReadOnlyList<string> names, Composition composition) =>
        Create(library, [.. names.Select(library.Find)], composition, interactions: null);

    /// <inheritdoc/>
    public override PcSaftModel WithComposition(Composition composition) =>
        new(_components, _interactions, composition);

    /// <summary>Returns the interaction between two different components.</summary>
    /// <param name="first">Index of a component.</param>
    /// <param name="second">Index of another component.</param>
    public PcSaftInteraction InteractionBetween(int first, int second)
    {
        ThrowIfNotPair(first, second);
        return _interactions[first, second];
    }

    /// <summary>Returns a model with another interaction between two components. This model is not changed.</summary>
    /// <param name="first">Index of a component.</param>
    /// <param name="second">Index of another component.</param>
    /// <param name="interaction">The new parameters.</param>
    public PcSaftModel WithInteraction(int first, int second, PcSaftInteraction interaction)
    {
        ArgumentNullException.ThrowIfNull(interaction);
        ThrowIfNotPair(first, second);
        var changed = (PcSaftInteraction[,])_interactions.Clone();
        changed[first, second] = interaction;
        changed[second, first] = interaction;
        return new PcSaftModel(_components, changed, Composition);
    }

    /// <summary>Finds the state from two known properties, given in any order.</summary>
    /// <param name="first">The first known property.</param>
    /// <param name="firstValue">Its value in SI units.</param>
    /// <param name="second">The second known property.</param>
    /// <param name="secondValue">Its value in SI units.</param>
    /// <param name="imposedPhase">
    /// For temperature with pressure: which phase is meant, even if it is only metastable. For temperature with
    /// density: a liquid or a gas is taken as uniform. In both cases the stability is not checked. "Two-phase" with a
    /// density is an error if the fluid is uniform. Otherwise the imposed phase has no effect.
    /// </param>
    /// <remarks>
    /// Possible are temperature with pressure, density or vapour quality, and pressure with vapour quality. If a mixture
    /// separates into two liquids, the lighter one takes the place of the vapour. More than two phases are refused.
    /// </remarks>
    /// <inheritdoc cref="FluidModel.StateAt" path="/exception"/>
    public override MixtureState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null)
    {
        (KnownProperty a, KnownProperty b) = KnownProperty.Sort(
            ToMolar(KnownProperty.Finite(first, firstValue)), ToMolar(KnownProperty.Finite(second, secondValue)));
        ThrowIfOutOfRange(a);
        ThrowIfOutOfRange(b);
        FlashResult result = (a.Property, b.Property) switch
        {
            (Property.Temperature, Property.Pressure) => FindPhaseAt(a.Value, b.Value, imposedPhase),
            (Property.Temperature, Property.MolarQuality) => _flash.AtTemperatureAndQuality(a.Value, b.Value),
            (Property.Pressure, Property.MolarQuality) => _flash.AtPressureAndQuality(a.Value, b.Value),
            (Property.Temperature, Property.MolarDensity) => FindPhaseWith(b.Value, a.Value, imposedPhase),
            (Property.Temperature or Property.Pressure, Property.MassQuality) => FindMassQuality(a, b.Value),
            _ => throw new UnsupportedInputException(
                $"PC-SAFT cannot start from {first} and {second}. Possible are temperature with pressure, density or "
                + $"vapour quality, and pressure with vapour quality."),
        };
        return new PcSaftState(this, result);
    }

    /// <summary>
    /// Returns the molar mass or the gas constant. The other constants, for example those of the critical point, are
    /// not part of PC-SAFT.
    /// </summary>
    /// <param name="property">The constant.</param>
    /// <exception cref="PropertyNotAvailableException">PC-SAFT does not have this constant.</exception>
    public override double Constant(Property property) => property switch
    {
        Property.MolarMass => MolarMass,
        Property.GasConstant => PhysicalConstants.Gas,
        _ => throw new PropertyNotAvailableException($"PC-SAFT does not provide the constant {property}."),
    };

    /// <summary>Returns the mole fractions of all components from those that are present.</summary>
    internal double[] Expand(ReadOnlySpan<double> fractionsOfPresent)
    {
        var fractions = new double[_components.Length];
        for (int k = 0; k < _present.Length; k++)
        {
            fractions[_present[k]] = fractionsOfPresent[k];
        }

        return fractions;
    }

    private static PcSaftModel Create(
        PcSaftLibrary library,
        PcSaftComponent[] components,
        Composition composition,
        IReadOnlyDictionary<(int First, int Second), PcSaftInteraction>? interactions)
    {
        Dictionary<(int, int), PcSaftInteraction> ownInteractions = SmallerIndexFirst(interactions, components.Length);
        var matrix = new PcSaftInteraction[components.Length, components.Length];
        for (int j = 0; j < components.Length; j++)
        {
            for (int i = 0; i < j; i++)
            {
                if (components[i].CasNumber == components[j].CasNumber)
                {
                    throw new UnknownFluidException(
                        $"{components[i]} is in the mixture twice. Name it once, with the sum of both fractions.");
                }

                PcSaftInteraction interaction = ownInteractions.GetValueOrDefault((i, j))
                    ?? library.InteractionBetween(components[i], components[j]);
                matrix[i, j] = interaction;
                matrix[j, i] = interaction;
            }
        }

        return new PcSaftModel(components, matrix, composition);
    }

    /// <summary>Brings the indices of each pair in the same order, and refuses pairs that make no sense.</summary>
    private static Dictionary<(int, int), PcSaftInteraction> SmallerIndexFirst(
        IReadOnlyDictionary<(int First, int Second), PcSaftInteraction>? interactions, int componentCount)
    {
        var result = new Dictionary<(int, int), PcSaftInteraction>();
        foreach (((int first, int second), PcSaftInteraction interaction) in interactions ?? result)
        {
            (int smaller, int larger) = first < second ? (first, second) : (second, first);
            if (smaller < 0 || larger >= componentCount || smaller == larger)
            {
                throw new ArgumentException(
                    $"An interaction is given for ({first}, {second}). These are not two different components of the "
                    + $"{componentCount}, which are counted from 0.",
                    nameof(interactions));
            }

            if (!result.TryAdd((smaller, larger), interaction))
            {
                throw new ArgumentException(
                    $"The interaction of the components {smaller} and {larger} is given twice, in both orders.",
                    nameof(interactions));
            }
        }

        return result;
    }

    private static void ThrowIfImpossible(PcSaftComponent[] components, Composition composition)
    {
        if (components.Length != composition.Count)
        {
            throw new ArgumentException(
                $"There are {components.Length} components, but {composition.Count} mole fractions.", nameof(composition));
        }

        if (components.FirstOrDefault(component => !HasPossibleParameters(component)) is { } wrong)
        {
            throw new ArgumentException(
                $"The molar mass and the parameters m, sigma and u of {wrong} must be positive. Only an ion can have u = 0.",
                nameof(components));
        }

        if (components.FirstOrDefault(component => !HasPossibleEffects(component)) is { } strange)
        {
            throw new ArgumentException(
                $"The hydrogen bonds and dipoles of {strange} must be described by numbers that are not negative, and its charge "
                + $"by a finite one.",
                nameof(components));
        }

        bool hasIons = components.Where((component, i) => component.IsIon && composition[i] > 0).Any();
        bool hasWater = components.Where((component, i) => component.IsWater && composition[i] > 0).Any();
        if (hasIons && !hasWater)
        {
            throw new UnknownFluidException("PC-SAFT can only calculate ions that are dissolved in water.");
        }
    }

    /// <summary>
    /// The diameter of water is not used, so its file has only a placeholder. Ions can do without the attraction u.
    /// </summary>
    private static bool HasPossibleParameters(PcSaftComponent component)
    {
        double[] parameters =
        [
            component.MolarMass,
            component.SegmentNumber,
            component.IsWater ? 1 : component.SegmentDiameter,
            component.IsIon && component.DispersionEnergy == 0 ? 1 : component.DispersionEnergy,
        ];
        return parameters.All(value => value is > 0 and < double.PositiveInfinity);
    }

    /// <summary>Everything that is not mentioned is zero.</summary>
    private static bool HasPossibleEffects(PcSaftComponent component)
    {
        double[] effects =
        [
            component.DipoleMoment,
            component.DipoleNumber,
            component.Association?.Energy ?? 0,
            component.Association?.Volume ?? 0,
            Math.Abs(component.Charge),
        ];
        return effects.All(value => value is >= 0 and < double.PositiveInfinity);
    }

    private PcSaftEquation CreateEquation(PcSaftComponent[] present)
    {
        var interactions = new PcSaftInteraction[present.Length, present.Length];
        for (int i = 0; i < present.Length; i++)
        {
            for (int j = 0; j < present.Length; j++)
            {
                interactions[i, j] = _interactions[_present[i], _present[j]];
            }
        }

        return new PcSaftEquation(present, interactions);
    }

    /// <summary>Densities are converted. The quality of a pure substance is the same per mass and per mole.</summary>
    private KnownProperty ToMolar(KnownProperty known) => known.Property switch
    {
        Property.MassDensity => new KnownProperty(Property.MolarDensity, known.Value / MolarMass),
        Property.MassQuality when _present.Length == 1 => known with { Property = Property.MolarQuality },
        _ => known,
    };

    private void ThrowIfOutOfRange(KnownProperty known)
    {
        (double lowest, double highest) = _equationOfPresent.TemperatureRange;
        string? problem = known switch
        {
            { Property: Property.Temperature, Value: var t } when t < lowest || t > highest => _equationOfPresent.HasWater
                ? InvariantText.Of($"With water the equation holds from {lowest} K to {highest} K.")
                : InvariantText.Of($"The equation can be used from {lowest:G4} K on."),
            { Property: Property.Pressure or Property.MolarDensity, Value: <= 0 } => "It must be positive.",
            { Property: Property.MolarQuality or Property.MassQuality, Value: not (>= 0 and <= 1) } =>
                "It must be between 0 and 1.",
            _ => null,
        };
        if (problem is not null)
        {
            throw new OutOfRangeException($"The value {known.Value} is not possible for {known.Property}. {problem}");
        }
    }

    private FlashResult FindPhaseAt(double temperature, double pressure, Phase? imposedPhase) => imposedPhase switch
    {
        null => _flash.AtTemperatureAndPressure(temperature, pressure),
        Phase.Liquid or Phase.SupercriticalLiquid =>
            _flash.AtTemperatureAndPressure(temperature, pressure, isLiquid: true),
        Phase.Gas or Phase.SupercriticalGas or Phase.Supercritical =>
            _flash.AtTemperatureAndPressure(temperature, pressure, isLiquid: false),
        _ => throw new UnsupportedInputException(
            $"The phase {imposedPhase} cannot be imposed on a temperature with a pressure. Use a vapour quality instead."),
    };

    private FlashResult FindPhaseWith(double density, double temperature, Phase? imposedPhase)
    {
        double[] fractions = [.. _present.Select(i => Composition[i])];
        double highest = PcSaftEquation.DensityAtPacking(
            UniformPhase.HighestPacking, _equationOfPresent.ChainsAt(temperature, fractions));
        if (density > highest)
        {
            throw new OutOfRangeException(
                $"The density {density} mol/m³ is too high: from {highest:G6} mol/m³ on, the molecules would overlap.");
        }

        if (imposedPhase is { } name and not Phase.TwoPhase)
        {
            return _flash.AtTemperatureAndDensity(temperature, density, name);
        }

        FlashResult result = _flash.AtTemperatureAndDensity(temperature, density);
        return imposedPhase is null || result.Pair is not null
            ? result
            : throw new OutOfRangeException(
                $"The phase was imposed as two-phase, but the fluid is uniform at {temperature} K and {density} mol/m³.");
    }

    /// <summary>Searches the molar vapour quality of a mixture that belongs to a mass-based one.</summary>
    private FlashResult FindMassQuality(KnownProperty condition, double massQuality)
    {
        FlashResult At(double quality) => condition.Property == Property.Temperature
            ? _flash.AtTemperatureAndQuality(condition.Value, quality)
            : _flash.AtPressureAndQuality(condition.Value, quality);

        if (massQuality is 0 or 1)
        {
            return At(massQuality);
        }

        // The molar mass of the vapour lies between those of the lightest and the heaviest component that evaporates.
        double[] masses = [.. _present.Where(i => !_components[i].IsIon).Select(i => _components[i].MolarMass)];
        double lowest = massQuality * MolarMass / masses.Max();
        double highest = Math.Min(1, massQuality * MolarMass / masses.Min());
        if (lowest >= 1)
        {
            throw new OutOfRangeException(
                $"The vapour quality cannot be {massQuality} kg/kg, because ions do not evaporate.");
        }

        // A secant search for the quality that follows from itself. It stays near the solution, because far from it there
        // may be no liquid and vapour at all.
        const int MaximumSteps = 50;
        const double SufficientChange = 1e-13;
        double last = Math.Clamp(massQuality, lowest, highest);
        double lastExcess = ExcessAt(last);
        double quality = Math.Clamp(last - lastExcess, lowest, highest);
        for (int i = 0; i < MaximumSteps && Math.Abs(quality - last) > SufficientChange; i++)
        {
            double excess = ExcessAt(quality);
            double slope = (excess - lastExcess) / (quality - last);
            (last, lastExcess) = (quality, excess);
            quality = Math.Clamp(quality - excess / (slope > 0 ? slope : 1), lowest, highest);
        }

        return Math.Abs(quality - last) <= SufficientChange
            ? At(quality)
            : throw new SolutionNotFoundException($"The state with the vapour quality {massQuality} kg/kg was not found.");

        double ExcessAt(double x) => x - massQuality * MolarMass / MolarMassOf(At(x).Pair!.Vapour);
    }

    private double MolarMassOf(UniformPhase phase)
    {
        double sum = 0;
        for (int k = 0; k < _present.Length; k++)
        {
            sum += phase.Fractions[k] * _components[_present[k]].MolarMass;
        }

        return sum;
    }
}
