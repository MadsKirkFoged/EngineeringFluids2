namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds out whether a uniform mixture is stable, or whether it would rather split into several phases.
/// </summary>
/// <remarks>
/// <para>
/// M. L. Michelsen, The isothermal flash problem, part I: Stability, Fluid Phase Equilib. 9 (1982) 1. If a trace of a second
/// phase with the composition w is formed, the Gibbs energy changes by the tangent plane distance
/// <code>
/// tpd(w) = sum_i w_i·(ln f_i(w) - ln f_i(mixture))      (in units of R·T)
/// </code>
/// The mixture is stable if no composition has a negative distance. It is enough to look at the minima of this function. A
/// search starts from every kind of phase that might form: a gas, a liquid, and each component by itself, which finds
/// liquids that do not mix.
/// </para>
/// </remarks>
/// <param name="equation">The equation of the components.</param>
internal sealed class StabilityTest(IMixtureEquation equation)
{
    /// <summary>
    /// The distance has to be more negative than this. It is zero for a phase that is in equilibrium with the mixture, and
    /// that is only known with the accuracy of <see cref="EquilibriumSolver"/>.
    /// </summary>
    public const double SmallestDistance = -1e-9;

    /// <summary>
    /// Finds phases that lower the Gibbs energy when they are formed from a uniform mixture.
    /// </summary>
    /// <param name="mixture">The uniform mixture.</param>
    /// <returns>
    /// The phases, or nothing if the mixture is stable. Each one is searched when it is asked for, and one is enough to show
    /// that the mixture is not stable.
    /// </returns>
    public IEnumerable<UniformPhase> FindBetterPhases(UniformPhase mixture)
    {
        var search = new StabilitySearch(equation, [mixture], isAnyEnough: false);
        return search.From(search.StartingPoints());
    }

    /// <summary>
    /// The same as the first one of <see cref="FindBetterPhases(UniformPhase)"/>, but not at its lowest point. This is enough to
    /// show that the mixture is not stable, and usually also to find the phases into which it splits.
    /// </summary>
    public UniformPhase? FindAnyBetterPhase(UniformPhase mixture)
    {
        var search = new StabilitySearch(equation, [mixture], isAnyEnough: true);
        return search.From(search.StartingPoints()).FirstOrDefault();
    }

    /// <summary>
    /// The same as the first one of <see cref="FindBetterPhases(PhasePair)"/>, but not at its lowest point. This is enough to show
    /// that the two phases are not stable.
    /// </summary>
    public UniformPhase? FindAnyBetterPhase(PhasePair pair) => FindBetterPhases(pair, isAnyEnough: true).FirstOrDefault();

    /// <summary>
    /// Whether no third phase is more stable than liquid and vapour in equilibrium. The complete search of
    /// <see cref="FindBetterPhases(PhasePair)"/> has given the same answer in all comparisons, but it takes longer.
    /// </summary>
    public bool IsStable(PhasePair pair) => FindAnyBetterPhase(pair) is null;

    /// <summary>
    /// Finds phases that are more stable than liquid and vapour in equilibrium. Both have the same tangent plane, so only the
    /// liquid is tested. But the third phase can be another liquid whose composition lies between both, so searches also start
    /// there.
    /// </summary>
    public IEnumerable<UniformPhase> FindBetterPhases(PhasePair pair) => FindBetterPhases(pair, isAnyEnough: false);

    private IEnumerable<UniformPhase> FindBetterPhases(PhasePair pair, bool isAnyEnough)
    {
        var search = new StabilitySearch(equation, [pair.Liquid, pair.Vapour], isAnyEnough);
        return search.From(search.StartingPoints().Concat(search.LiquidsBetween(pair.Liquid, pair.Vapour)));
    }

    /// <summary>
    /// Whether neither another density of the same composition nor any other phase would lower the Gibbs energy.
    /// </summary>
    /// <param name="mixture">The uniform mixture.</param>
    /// <param name="smallestGain">The gain that counts, for one mole and divided by R·T.</param>
    public bool IsStable(UniformPhase mixture, double smallestGain = -SmallestDistance)
    {
        var phases = new PhaseFactory(equation, mixture.Point.Temperature, mixture.Point.Pressure);
        double[] fractions = [.. mixture.Composition];
        return !IsBetter(phases.Create(fractions, Side.Gas))
            && !IsBetter(phases.Create(fractions, Side.Liquid))
            && !FindBetterPhases(mixture)
                .Any(other => DistanceOf(other, mixture.LogReducedFugacities) < -smallestGain);

        bool IsBetter(UniformPhase? other) =>
            other?.ReducedGibbsEnergy < mixture.ReducedGibbsEnergy - smallestGain;
    }

    /// <summary>
    /// Whether the equation knows the liquids of all components at the condition of a mixture. Far below its freezing point,
    /// the equation of water has none. Then nobody can tell whether water would separate, and "stable" only means that nothing
    /// better was found.
    /// </summary>
    public bool KnowsAllLiquids(UniformPhase mixture)
    {
        var phases = new PhaseFactory(equation, mixture.Point.Temperature, mixture.Point.Pressure);
        return !Enumerable.Range(0, mixture.Composition.Count)
            .Any(i => phases.LacksLiquid(AlmostPure(i, mixture.Composition)));
    }

    /// <summary>The components of which the equation has no liquid when they are pure, although there must be one.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public IEnumerable<MixtureComponent> ComponentsWithoutLiquid(double temperature, double pressure) =>
        equation.Components.Where((_, i) =>
            new PhaseFactory(equation.Among([i]), temperature, pressure).LacksLiquid([1]));

    /// <summary>The tangent plane distance of a phase, divided by R·T.</summary>
    /// <param name="phase">The phase that might form.</param>
    /// <param name="reference">ln(f_i / p) of the mixture.</param>
    public static double DistanceOf(UniformPhase phase, double[] reference)
    {
        double[] fugacities = phase.LogReducedFugacities;
        return phase.Composition.Average(i => fugacities[i] - reference[i]);
    }

    /// <summary>
    /// The amounts of a component with a little of the others. There can be several kinds of liquid, also of the light
    /// components, but only one gas.
    /// </summary>
    public static double[] AlmostPure(int component, Composition mixture)
    {
        const double Impurity = 0.02;
        return With(component, Impurity, mixture);
    }

    /// <summary>The amounts in one mole of a component together with a part of a mole of the mixture.</summary>
    public static double[] With(int component, double partOfMixture, Composition mixture) =>
        [.. mixture.Select((fraction, i) => partOfMixture * fraction + (i == component ? 1 : 0))];
}
