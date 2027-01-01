using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds the stable state of a mixture from any two of temperature, pressure, density and energies, if that is possible without a
/// long search.
/// </summary>
/// <remarks>
/// <para>
/// The other searches of this folder vary one variable and examine the mixture anew for every value of it. This one looks for a
/// uniform state with both properties first, whether it is stable or not: <see cref="JointUniformSearch"/>. Then the stable state at the
/// temperature and pressure found is either this one, or it has two phases, which are close to the wanted ones:
/// <see cref="JointSplit"/>.
/// </para>
/// <para>
/// Every result is checked: it is stable, its densities belong to gas and liquid, and the equations have the liquids of all
/// components. This makes it the right one, because two stable states cannot share both properties. At constant pressure the enthalpy
/// and the entropy of stable states only rise with the temperature. The same follows from the second law for density with
/// temperature, entropy or internal energy, and for entropy with another energy. If anything is in doubt, there is no result, and
/// a thorough search has to decide.
/// </para>
/// <para>
/// For pressure with internal energy and for density with enthalpy this is not a law. But the heat capacity is much larger than the
/// other term of the slope, and no exception was found. Pressure with density is the exception: see
/// <see cref="CanHaveTwoTemperatures"/>.
/// </para>
/// </remarks>
/// <param name="equation">The equation of the components.</param>
/// <param name="whole">The composition of the whole mixture.</param>
/// <param name="uniform">Knows the range of temperatures in which all searches look for a state.</param>
internal sealed class DirectFlash(IMixtureEquation equation, Composition whole, UniformFlash uniform)
{
    private readonly IMixtureAtComposition _mixture = equation.At(whole);
    private readonly EquilibriumSolver _solver = new(equation, whole);
    private readonly StabilityTest _stability = new(equation);

    /// <summary>In K. A temperature at which the mixture is certainly a fluid.</summary>
    private readonly double _usualTemperature = whole.Average(i => equation.Components[i].CriticalTemperature);

    /// <summary>Whether two properties belong to one stable state only.</summary>
    /// <remarks>
    /// At one temperature, several pressures can have the same energy. Enthalpy and internal energy together hardly determine a state,
    /// because they only differ by p·v. A pressure and a density rarely belong to two states, so <see cref="TryFind"/> tells these apart.
    /// </remarks>
    /// <param name="first">The one that comes first in <see cref="KnownProperty.Sort"/>.</param>
    /// <param name="second">The other one.</param>
    public static bool IsUnambiguous(Property first, Property second) => (first, second) switch
    {
        (Property.Temperature, Property.MolarDensity) => true,
        (Property.Pressure or Property.MolarDensity, _) => second != first && IsDensityOrEnergy(second),
        (Property.MolarEnthalpy, Property.MolarEntropy) => true,
        (Property.MolarEntropy, Property.MolarInternalEnergy) => true,
        _ => false,
    };

    private static bool IsDensityOrEnergy(Property property) => property
        is Property.MolarDensity or Property.MolarEnthalpy or Property.MolarEntropy or Property.MolarInternalEnergy;

    /// <summary>Finds the state.</summary>
    /// <param name="first">One of two properties for which <see cref="IsUnambiguous"/> is true.</param>
    /// <param name="second">The other one.</param>
    /// <returns>The state, or null if the search does not find it or if there is any doubt about it.</returns>
    public StableState? TryFind(KnownProperty first, KnownProperty second)
    {
        try
        {
            return Find(first, second);
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }

    private StableState? Find(KnownProperty first, KnownProperty second)
    {
        var equilibrium = new PhaseEquilibrium(equation, whole);
        double? temperature = null; // of the first uniform state
        foreach ((double start, double density) in UniformStarts(first, second))
        {
            if (JointUniformSearch.Find(_mixture.Equation, start, density, first, second) is not { } found)
            {
                continue;
            }

            temperature ??= found.Temperature;
            double pressure = first.Property == Property.Pressure ? first.Value : found.Pressure;
            UniformPhase? uniform = MostStableAt(found.Temperature, pressure);
            bool isSame = IsSame(found.Density, uniform?.Density);
            if (uniform is null || (!isSame && IsTemperatureOrPressure(first)))
            {
                continue; // The mixture never takes this state, and a stability test would take longer than another start.
            }

            StableState? stable = equilibrium.TryFindRoughly(uniform);
            if (stable?.Pair is { } pair)
            {
                return FindBoiling(pair, first, second) ?? FindBoilingAnywhere(temperature, first, second);
            }

            if (stable is not null && isSame)
            {
                bool isCertain = found.IsStable && IsInRange(stable)
                    && (!CanHaveTwoTemperatures(first, second) || found.GradientOf(Property.Pressure).X > 0);
                return isCertain
                    ? new StableState(new UniformPhase(_mixture, found.Temperature, pressure, found.Density))
                    : null;
            }
        }

        return FindBoilingAnywhere(temperature, first, second);
    }

    private static bool IsTemperatureOrPressure(KnownProperty known) =>
        known.Property is Property.Temperature or Property.Pressure;

    /// <summary>
    /// Whether two stable states can have both properties. Most mixtures expand when they are heated at constant pressure, but not
    /// water below 277 K, and not all that boil. The thorough search returns the warmer state. So a result that contracts when it is
    /// heated is not certain.
    /// </summary>
    private static bool CanHaveTwoTemperatures(KnownProperty first, KnownProperty second) =>
        (first.Property, second.Property) is (Property.Pressure, Property.MolarDensity);

    /// <summary>The uniform state that the mixture would take, or null at a negative pressure.</summary>
    private UniformPhase? MostStableAt(double temperature, double pressure) =>
        pressure > 0 ? new PhaseFactory(equation, temperature, pressure).MostStable(whole) : null;

    /// <summary>
    /// Whether two densities belong to the same state. The pressure of a cold liquid is rounded, so they are not equal.
    /// </summary>
    private static bool IsSame(double density, double? other)
    {
        const double Rounding = 1e-6;
        return other is { } known && Math.Abs(density / known - 1) < Rounding;
    }

    private bool IsInRange(StableState state) =>
        state.Point.Temperature >= uniform.LowestTemperature
        && state.Point.Temperature <= uniform.HighestTemperature
        && state.Point.Pressure <= _mixture.Limits.MaximumPressure
        && _stability.KnowsAllLiquids(state.LightestPhase);

    // ---- Where to start. No result depends on these numbers. ----

    /// <summary>A gas and a liquid, first the one that seems to be closer. If the density is known, one start is enough.</summary>
    private IEnumerable<(double Temperature, double Density)> UniformStarts(KnownProperty first, KnownProperty second)
    {
        const double WarmGas = 1.3; // times the usual temperature
        const double UsualLiquid = 0.75;
        const double ThinGas = 0.05; // times the density between gas and liquid
        const double DenseLiquid = 2.7;
        const double UsualPressure = 1e6;
        double middle = _mixture.DensityBetweenGasAndLiquid;
        double? pressure = ValueOf(Property.Pressure);
        if (ValueOf(Property.MolarDensity) is { } density)
        {
            yield return (ValueOf(Property.Temperature) ?? _usualTemperature, density);
            yield break;
        }

        double warm = WarmGas * _usualTemperature;
        double idealDensity = pressure / (_mixture.Equation.GasConstant * warm) ?? ThinGas * middle;
        (double, double) gas = (warm, Math.Min(idealDensity, middle));

        double cool = UsualLiquid * _usualTemperature;
        double? liquidDensity = DensityApproach.From(Side.Liquid, _mixture, cool, pressure ?? UsualPressure).Density;
        (double, double) liquid = (cool, liquidDensity ?? DenseLiquid * middle);
        bool startsWithLiquid = SeemsToBeLiquid(liquid, second);
        yield return startsWithLiquid ? liquid : gas;
        yield return startsWithLiquid ? gas : liquid;

        double? ValueOf(Property property) =>
            first.Property == property ? first.Value : second.Property == property ? second.Value : null;
    }

    /// <summary>Whether a liquid, if it kept its heat capacity, would have the wanted energy at a temperature at which it exists.</summary>
    private bool SeemsToBeLiquid((double Temperature, double Density) liquid, KnownProperty energy)
    {
        const double HottestLiquid = 1.1; // times the usual temperature
        HomogeneousState state = _mixture.Equation.At(liquid.Temperature, liquid.Density);
        double temperature = state.Temperature
            + (energy.Value - state[energy.Property]) / state.GradientOf(energy.Property).X;
        return temperature < HottestLiquid * _usualTemperature;
    }

    // ---- Two phases. ----

    /// <summary>Starts in the middle of the range in which the mixture boils at a given or a usual temperature or pressure.</summary>
    /// <param name="temperature">In K. That of a uniform state with both properties, or null if none was found.</param>
    /// <param name="first">One property.</param>
    /// <param name="second">The other one.</param>
    private StableState? FindBoilingAnywhere(double? temperature, KnownProperty first, KnownProperty second)
    {
        const double UsualForBoiling = 0.7; // times the usual temperature
        const double HighestForBoiling = 0.85;
        const double HalfEvaporated = 0.5;
        var candidates = new QualityCandidates(equation, whole, _solver);
        KnownCondition[] conditions = IsTemperatureOrPressure(first)
            ? [KnownCondition.Of(first.Property, first.Value)]
            :
            [
                KnownCondition.OfTemperature(UsualForBoiling * _usualTemperature),
                KnownCondition.OfTemperature(Math.Min(temperature ?? double.PositiveInfinity, HighestForBoiling * _usualTemperature)),
            ];
        return conditions
            .Select(condition => candidates.FromEstimate(condition, HalfEvaporated))
            .OfType<PhasePair>()
            .Select(start => FindBoiling(start, first, second))
            .FirstOrDefault(state => state is not null);
    }

    private StableState? FindBoiling(PhasePair start, KnownProperty first, KnownProperty second) =>
        new JointSplit(whole, _solver).Solve(start, first, second)?.WithDenserLiquid() is { } pair
        && new StableState(pair) is var state && IsExact(state, first) && IsExact(state, second)
        && PhaseSplit.IsRealSplit(pair) && IsInRange(state) && IsStable(pair)
        && (!CanHaveTwoTemperatures(first, second) || ExpandsWhenHeated(pair))
            ? state
            : null;

    /// <summary>Compares two phases with those at a slightly different temperature. Next to a dew point only the colder ones exist.</summary>
    private bool ExpandsWhenHeated(PhasePair pair)
    {
        const double SmallStep = 1e-5; // as a part of the temperature. Some blends boil within 0.01 K.
        var split = new PhaseSplit(equation, whole);
        return split.FindNear(pair, pair.Temperature * (1 + SmallStep), pair.Pressure) is { } heated ? heated.Density < pair.Density
            : split.FindNear(pair, pair.Temperature * (1 - SmallStep), pair.Pressure) is { } cooled && cooled.Density > pair.Density;
    }

    /// <summary>
    /// Whether a state has a given property. Far below the freezing point, rounding errors can hide the last digits of a phase.
    /// </summary>
    private static bool IsExact(StableState state, KnownProperty wanted)
    {
        const double Tolerance = 1e-10; // relative to the value plus 1 in its unit
        return Math.Abs(state[wanted.Property] - wanted.Value) <= Tolerance * (Math.Abs(wanted.Value) + 1);
    }

    /// <summary>
    /// Whether both phases resist every disturbance and no third phase is more stable. Far below the freezing point, an equation can
    /// have a liquid that cools down when it is heated. Such a mixture could have the same energy at two temperatures.
    /// </summary>
    private bool IsStable(PhasePair pair)
    {
        var phases = new PhaseFactory(equation, pair.Temperature, pair.Pressure);
        var properties = new PairProperties(pair);
        return properties.Liquid.IsStable && properties.Vapour.IsStable
            && phases.Confirms(pair.Liquid) && phases.Confirms(pair.Vapour)
            && _stability.IsStable(pair);
    }
}
