using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>Finds the state of a mixture when its enthalpy and its internal energy are given.</summary>
/// <remarks>
/// <para>
/// Their difference is p/rho. Uniform states are searched along the density: together with the internal energy it gives one
/// temperature, and p/rho is compared. Boiling states are searched along the pressure in the same way, together with the
/// enthalpy.
/// </para>
/// <para>
/// This pair says little about the pressure of a thin gas, because both energies depend almost only on the temperature there.
/// And several states can have the same two energies: a liquid under high pressure and a colder mixture of liquid and vapour, for
/// example. Then the error names all of them, and an imposed phase can select one.
/// </para>
/// </remarks>
/// <param name="equation">The equation of the components.</param>
/// <param name="whole">The composition of the whole mixture.</param>
/// <param name="uniform">Finds the uniform states of this mixture. All calculations for the mixture can share it.</param>
internal sealed class EnthalpyInternalEnergyFlash(IMixtureEquation equation, Composition whole, UniformFlash uniform)
{
    /// <summary>The largest error of p/rho, relative to the enthalpy plus 1 J/mol.</summary>
    private const double Tolerance = 1e-8;

    /// <summary>The qualities of the boiling liquid and of the condensing vapour.</summary>
    private static readonly double[] s_saturatedQualities = [0, 1];

    private readonly MixtureLimits _limits = equation.At(whole).Limits;
    private readonly double _highestDensity = equation.At(whole).HighestPossibleDensity;
    private readonly UniformFlash _uniform = uniform;
    private readonly PropertyFlash _boiling = new(equation, whole, uniform);
    private readonly QualityFlash _quality = new(equation, whole);

    /// <summary>Finds temperature, pressure and phases.</summary>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="internalEnergy">In J/mol.</param>
    /// <exception cref="OutOfRangeException">The pressure would be negative.</exception>
    /// <exception cref="AmbiguousStateException">There are several states.</exception>
    /// <exception cref="SolutionNotFoundException">There is none.</exception>
    public StableState Find(double enthalpy, double internalEnergy) => SelectOne(
        enthalpy,
        internalEnergy,
        _uniform.WithEnergies(enthalpy, internalEnergy)
            .Select(phase => _boiling.IsStable(phase) ? new StableState(phase) : FindSaturated(phase))
            .OfType<StableState>()
            .Concat(FindBoiling(enthalpy, internalEnergy)));

    /// <summary>Finds a state with two phases only.</summary>
    /// <inheritdoc cref="Find"/>
    public StableState FindTwoPhases(double enthalpy, double internalEnergy) =>
        SelectOne(enthalpy, internalEnergy, FindBoiling(enthalpy, internalEnergy));

    /// <summary>
    /// Finds a uniform state, without asking whether the mixture would rather split. A thin gas and a dense one often have the same
    /// two values. Then the thin one is meant.
    /// </summary>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="internalEnergy">In J/mol.</param>
    /// <param name="phase">The phase that is asked for.</param>
    /// <param name="isOfPhase">Whether a state is of this phase.</param>
    /// <inheritdoc cref="Find" path="/exception"/>
    public StableState FindUniform(
        double enthalpy, double internalEnergy, Phase phase, Func<UniformPhase, bool> isOfPhase)
    {
        UniformPhase[] all = [.. _uniform.WithEnergies(enthalpy, internalEnergy).Where(isOfPhase)];
        UniformPhase[] usual = [.. all.Where(state => state.HasUsualDensityOf(phase))];
        return SelectOne(
            enthalpy, internalEnergy, (usual.Length > 0 ? usual : all).Select(state => new StableState(state)));
    }

    /// <summary>
    /// Exactly at a bubble point or a dew point, the last digits decide whether a uniform state is stable. It is the saturated
    /// phase then.
    /// </summary>
    private StableState? FindSaturated(UniformPhase uniform)
    {
        const double Rounding = 1e-8;
        return s_saturatedQualities
            .Select(quality => _quality.TryFind(KnownCondition.OfPressure(uniform.Point.Pressure), quality))
            .OfType<PhasePair>()
            .Where(pair => Math.Abs(pair.Temperature / uniform.Point.Temperature - 1) < Rounding
                && Math.Abs(pair.Density / uniform.Density - 1) < Rounding)
            .Select(pair => new StableState(pair))
            .FirstOrDefault();
    }

    private IEnumerable<StableState> FindBoiling(double enthalpy, double internalEnergy)
    {
        const int Halvings = 20; // Two states can lie on both sides of the border, very close to each other.
        double wanted = enthalpy - internalEnergy;
        var known = new Dictionary<double, double>(); // The search asks for some states again.
        var search = new RootSearch(
            DifferenceAt, (_, difference) => Math.Abs(difference) <= Tolerance * (Math.Abs(enthalpy) + 1), Halvings);
        return search.AllAmong(LogPressuresFor(wanted)).Select(BoilingStateAt).OfType<StableState>();

        double DifferenceAt(double logPressure)
        {
            if (!known.TryGetValue(logPressure, out double difference))
            {
                difference = BoilingStateAt(logPressure) is { Point: var point }
                    ? point.Pressure / point.Density - wanted
                    : double.NaN;
                known.Add(logPressure, difference);
            }

            return difference;
        }

        StableState? BoilingStateAt(double logPressure) =>
            _boiling.TryFindBoiling(Math.Exp(logPressure), Property.MolarEnthalpy, enthalpy);
    }

    /// <summary>
    /// ln p from almost a vacuum to the highest pressure of the equations, or to that at which p/rho would need a density that is
    /// not possible.
    /// </summary>
    /// <param name="ratio">p/rho in J/mol.</param>
    private IEnumerable<double> LogPressuresFor(double ratio)
    {
        const double LowestPressure = 100;
        const double LongestStep = 0.5;
        double highestPressure = Math.Min(_limits.MaximumPressure, ratio * _highestDensity);
        if (!(highestPressure > LowestPressure))
        {
            return [];
        }

        (double first, double last) = (Math.Log(LowestPressure), Math.Log(highestPressure));
        int count = (int)Math.Ceiling((last - first) / LongestStep);
        return Enumerable.Range(0, count + 1).Select(i => first + (last - first) * i / count);
    }

    private StableState SelectOne(double enthalpy, double internalEnergy, IEnumerable<StableState> found)
    {
        if (enthalpy <= internalEnergy)
        {
            throw new OutOfRangeException(
                $"The enthalpy {enthalpy} J/mol must be larger than the internal energy {internalEnergy} J/mol. Their "
                + $"difference is the pressure divided by the density.");
        }

        // A saturated state is found twice, as the end of the uniform states and of the boiling ones.
        StableState[] states = [.. found
            .DistinctBy(state => ((float)state.Point.Temperature, (float)state.Point.Pressure))
            .OrderBy(state => state.Point.Pressure)];

        // The equations often go on below their range, but a state within it is meant if there is one.
        StableState[] valid = [.. states.Where(state => state.Point.Temperature >= _limits.MinimumTemperature)];
        states = valid.Length > 0 ? valid : states;
        return states.Length switch
        {
            1 => states[0],
            0 => throw new SolutionNotFoundException(
                $"No state of the mixture with {Property.MolarEnthalpy} = {enthalpy} and {Property.MolarInternalEnergy} = "
                + $"{internalEnergy} was found up to {_limits.MaximumPressure:G8} Pa."),
            _ => throw new AmbiguousStateException(
                $"Several states have {Property.MolarEnthalpy} = {enthalpy} and {Property.MolarInternalEnergy} = "
                + $"{internalEnergy}: {string.Join(", ", states.Select(AsText))}. Give another property, or "
                + $"impose a phase if that tells them apart."),
        };
    }

    private static string AsText(StableState state) => InvariantText.Of(
        $"{state.Point.Temperature} K and {state.Point.Pressure} Pa ({(state.Pair is null ? "one phase" : "two phases")})");
}
