namespace ReferenceComparison.Judging;

/// <summary>Errors of the original with a phase that is imposed instead of determined.</summary>
internal static class ImposedPhaseDefects
{
    /// <summary>Number of densities at which the stability of a fluid is examined.</summary>
    private const int Steps = 400;

    public static readonly DefectRule[] All =
    [
        new("03-12.1", "A gas was imposed, but the density of the liquid is returned",
            e => IsImposed(e, "gas") && e.Ask("Dmolar") is { } density
                && (density > e.Fluid.CriticalMolarDensity || IsUnstableBetween(e, 0, density)))
        {
            RefusalIsRight = true,
        },

        new("03-12.1", "A gas was imposed, but of two states with the same property the one that is no gas is returned",
            e => e.Inputs is { ImposedPhase: "gas", HasEnergy: true } && e.Inputs.Has("T")
                && e.Ask("Dmolar") is { } density && e.AskUs("Dmolar") is { } ourDensity && ourDensity < density
                && IsUnstableBetween(e, ourDensity, density) && !IsUnstableBetween(e, 0, ourDensity))
        {
            HasSeveralSolutions = true,
        },

        new("03-12.1", "A gas was imposed that does not exist, and a state with other properties is returned",
            e => IsImposed(e, "gas") && ReturnedState.ContradictsInputs(e) && HasNoSuchGas(e))
        {
            RefusalIsRight = true,
        },

        new("03-12.1", "A liquid was imposed, but the density of the gas is returned",
            e => IsLiquidImposed(e) && e.Ask("Dmolar") is { } density
                && (density < e.Fluid.CriticalMolarDensity
                    || IsUnstableBetween(e, density, 3 * e.Fluid.CriticalMolarDensity)))
        {
            RefusalIsRight = true,
        },

        new("03-12.1", "A liquid was imposed, but the only density has a negative heat capacity, so no fluid is stable",
            e => IsLiquidImposed(e) && e.OnlyOriginalAnswers && e.Inputs.Are("T", "P") && e.Ask("Cvmolar") < 0
                && HasNoDenserSolution(e))
        {
            RefusalIsRight = true,
        },

        new("03-12.1", "A fluid that was declared to boil gets the density of a single phase and the quality -1",
            e => e.Inputs is { ImposedPhase: "twophase" } && e.OnlyOriginalAnswers
                && (e.Ask("Q") is < 0 or > 1 || ReturnedState.ContradictsInputs(e)))
        {
            RefusalIsRight = true,
        },

        new("03-12.4", "An imposed phase prevents that pressure with h, s or u leads to the right state",
            e => e.Inputs is { ImposedPhase: not null, HasEnergy: true } && e.Inputs.Has("P"))
        {
            SameQuestion = e => e.Question.At(e.Inputs with { ImposedPhase = null }),
        },
    ];

    private static bool IsLiquidImposed(Evidence e) =>
        e.Original.IsValue && e.Inputs.ImposedPhase is "liquid" or "supercritical_liquid"
        && e.Inputs.Has("T") && e.Inputs.ValueOf("T") < e.Ask("T_critical");

    /// <summary>Whether we refuse a phase that was imposed below the critical temperature.</summary>
    private static bool IsImposed(Evidence e, string phase) =>
        e.OnlyOriginalAnswers && e.Inputs.ImposedPhase == phase && e.Inputs.Has("T")
        && e.Inputs.ValueOf("T") < e.Ask("T_critical");

    /// <summary>
    /// Whether no gas has the given enthalpy, entropy or internal energy at the given temperature. All of them fall when a gas
    /// is compressed. So it is enough to look at the densest gas, which is just not unstable.
    /// </summary>
    private static bool HasNoSuchGas(Evidence e)
    {
        string? energy = new[] { e.Inputs.Name1, e.Inputs.Name2 }.FirstOrDefault(name => name != "T");
        if (!e.Inputs.HasEnergy || energy is null)
        {
            return false;
        }

        double temperature = e.Inputs.ValueOf("T");
        Inputs Gas(int step) =>
            new("T", temperature, "Dmolar", e.Fluid.CriticalMolarDensity * step / Steps, "gas");
        int densest = Enumerable.Range(1, Steps)
            .TakeWhile(step => e.For("d(P)/d(Dmolar)|T").AskAt(Gas(step)) > 0)
            .LastOrDefault();
        return densest is > 0 and < Steps && e.For(energy).AskAt(Gas(densest)) > e.Inputs.ValueOf(energy)
            && e.For(energy).AskAt(Gas(densest + 1)) > e.Inputs.ValueOf(energy);
    }

    /// <summary>
    /// Whether every liquid that is denser than the returned one has a higher pressure than the given one.
    /// </summary>
    private static bool HasNoDenserSolution(Evidence e)
    {
        const double Denser = 1 + 1e-6;
        double highest = 3 * e.Fluid.CriticalMolarDensity;
        return e.Ask("Dmolar") * Denser is { } low && low < highest
            && Enumerable.Range(0, Steps + 1)
                .Select(i => new Inputs(
                    "T", e.Inputs.ValueOf("T"), "Dmolar", low + (highest - low) * i / Steps, "gas")) // Never boiling.
                .All(state => e.For("P").AskAt(state) > e.Inputs.ValueOf("P"));
    }

    /// <summary>
    /// Whether the fluid is unstable somewhere between two densities, because its pressure falls when it is
    /// compressed. This region separates gas from liquid.
    /// </summary>
    private static bool IsUnstableBetween(Evidence e, double low, double high)
    {
        Evidence slope = e.For("d(P)/d(Dmolar)|T");
        double temperature = e.Inputs.ValueOf("T");
        return Enumerable.Range(0, Steps + 1)
            .Select(i => low + (high - low) * i / Steps)
            .Where(density => density > 0)
            .Any(density => slope.AskAt(new Inputs("T", temperature, "Dmolar", density, "gas")) < 0);
    }
}
