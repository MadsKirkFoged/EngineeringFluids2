using CoolPropSharp.Numerics;

namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>Finds the states of a mixture.</summary>
internal sealed class MixtureFlash : IFlash
{
    private readonly PcSaftEquation _equation;
    private readonly double[] _feed;
    private readonly Lazy<Volatility> _volatility;
    private readonly Lazy<PhaseSplit> _split;

    /// <param name="equation">The equation of the components.</param>
    /// <param name="feed">Mole fractions of all phases together, all positive.</param>
    public MixtureFlash(PcSaftEquation equation, double[] feed)
    {
        (_equation, _feed) = (equation, feed);
        _volatility = new Lazy<Volatility>(() => new Volatility(equation));
        _split = new Lazy<PhaseSplit>(() => new PhaseSplit(equation, _volatility.Value, feed));
    }

    /// <inheritdoc/>
    public FlashResult AtTemperatureAndPressure(double temperature, double pressure)
    {
        SplitResult split = _split.Value.FindAt(temperature, pressure);
        split.ThrowIfUnstable();
        return split.Uniform is { } uniform ? ResultOf(uniform, pressure) : ResultOf(split.Pair!);
    }

    /// <inheritdoc/>
    public FlashResult AtTemperatureAndPressure(double temperature, double pressure, bool isLiquid)
    {
        var isotherm = new Isotherm(_equation, temperature, _feed);
        UniformPhase phase = (isLiquid ? isotherm.FindLiquid(pressure) : isotherm.FindGas(pressure))
            ?? throw new SolutionNotFoundException(
                $"The mixture cannot be {(isLiquid ? "liquid" : "gaseous")} at {temperature} K and {pressure} Pa, not even "
                + $"as a metastable phase.");
        return FlashResult.Of(phase, pressure, NameOf(phase));
    }

    /// <inheritdoc/>
    public FlashResult AtTemperatureAndQuality(double temperature, double quality) => BestOf(
        new QualityLine(_equation, _volatility.Value, _feed, quality).FindAtTemperature(temperature),
        new Specification(_split.Value.Equations.LogTemperature, Math.Log(temperature)));

    /// <inheritdoc/>
    public FlashResult AtPressureAndQuality(double pressure, double quality) => BestOf(
        new QualityLine(_equation, _volatility.Value, _feed, quality).FindAtPressure(pressure),
        new Specification(_split.Value.Equations.LogPressure, Math.Log(pressure)));

    /// <inheritdoc/>
    public FlashResult AtTemperatureAndDensity(double temperature, double density)
    {
        var uniform = new UniformPhase(_equation, temperature, density, _feed);
        bool isPossible = !_equation.HasIons || NameOf(uniform) == Phase.Liquid;
        if (isPossible && uniform.PressureSlope > 0 && uniform.Pressure > 0
            && new StabilityTest(_equation, _volatility.Value).IsStable(uniform, uniform.Pressure))
        {
            return ResultOf(uniform, uniform.Pressure);
        }

        var wanted = new Specification(_split.Value.Equations.LogDensity, Math.Log(density));
        if (_split.Value.FindByEvaporation(temperature, wanted) is { } pair
            && _split.Value.IsStable(pair))
        {
            return ResultOf(pair);
        }

        if (_equation.HasIons)
        {
            throw NoPairWith(temperature, density);
        }

        try
        {
            PhasePair near = SolveFor(wanted, FindPairNear(temperature, density));
            new SplitResult(null, near, _split.Value.IsStable(near)).ThrowIfUnstable();
            return ResultOf(near);
        }
        catch (FluidPropertyException failure) when (failure is OutOfRangeException or SolutionNotFoundException)
        {
            throw NoPairWith(temperature, density, failure);
        }
    }

    /// <summary>Calculates two phases at the same temperature exactly, when they are known approximately.</summary>
    private PhasePair SolveFor(Specification wanted, PhasePair near)
    {
        EquilibriumEquations equations = _split.Value.Equations;
        double[] ratios = [.. _feed.Select((_, i) => near.Vapour.Fractions[i] / near.Liquid.Fractions[i])];
        return equations.Solve(
            equations.UnknownsOf(ratios, near.Temperature, near.Pressure, near.Quality),
            near,
            new Specification(equations.LogTemperature, Math.Log(near.Temperature)),
            wanted)?.Phases
            ?? throw new SolutionNotFoundException("The search did not converge.");
    }

    /// <inheritdoc/>
    public FlashResult AtTemperatureAndDensity(double temperature, double density, Phase name)
    {
        var phase = new UniformPhase(_equation, temperature, density, _feed);
        return FlashResult.Of(phase, phase.Pressure, name);
    }

    /// <summary>
    /// Searches the pressure at which liquid and vapour together have approximately a density. The higher the pressure,
    /// the denser they are.
    /// </summary>
    private PhasePair FindPairNear(double temperature, double density)
    {
        const double Factor = 3;
        const int MaximumSteps = 60;
        SplitResult? last = null;
        double ExcessAt(double logPressure)
        {
            SplitResult split = _split.Value.FindAt(temperature, Math.Exp(logPressure));
            last = split.Pair is null ? last : split;
            return Math.Log(split.Density / density);
        }

        double start = Math.Log(Math.Min(density * PhysicalConstants.Gas * temperature, 1e5));
        var here = new CurvePoint(start, ExcessAt(start));
        double direction = here.Y > 0 ? -Math.Log(Factor) : Math.Log(Factor);
        CurvePoint previous = here;
        for (int i = 0; i < MaximumSteps && Math.Sign(here.Y) == Math.Sign(previous.Y); i++)
        {
            previous = here;
            here = new CurvePoint(here.X + direction, ExcessAt(here.X + direction));
        }

        // The last pair that was seen is the closest one. It only has to be good enough for the exact solution.
        RootResult root = BracketedRoot.Brent(ExcessAt, previous, here, absoluteTolerance: 1e-6);
        if (!root.Found || last is null)
        {
            throw new SolutionNotFoundException("No pressure leads to this density.");
        }

        const double SmallExcess = 0.1;
        if (Math.Abs(Math.Log(last.Density / density)) > SmallExcess)
        {
            throw new SolutionNotFoundException(
                $"The density jumps at {last.Pair!.Pressure:G8} Pa, because more than two phases coexist there, but only two "
                + $"can be calculated. The uniform mixture is calculated if a phase is imposed.");
        }

        last.ThrowIfUnstable();
        return last.Pair!;
    }

    private static SolutionNotFoundException NoPairWith(double temperature, double density, Exception? reason = null) => new(
        InvariantText.Of($"The mixture is not uniform at {temperature} K and {density} mol/m³, but no liquid and vapour with "
            + $"this density were found. {reason?.Message}").TrimEnd());

    private static Phase NameOf(UniformPhase phase) =>
        phase.PackingFraction > PureCriticalPoint.TypicalPacking ? Phase.Liquid : Phase.Gas;

    /// <summary>
    /// Chooses the first stable liquid with its vapour. If there is none, it takes two stable liquids, as the original
    /// does.
    /// </summary>
    /// <param name="pairs">Two phases with the wanted quality.</param>
    /// <param name="known">Their temperature or their pressure.</param>
    private FlashResult BestOf(IEnumerable<PhasePair> pairs, Specification known)
    {
        SplitResult? best = null;
        foreach (PhasePair pair in pairs)
        {
            var candidate = new SplitResult(null, pair, _split.Value.IsStable(pair));
            if (candidate.IsStable && !pair.HasTwoLiquids)
            {
                return ResultOf(pair);
            }

            best = best is null || (candidate.IsStable && !best.IsStable) ? candidate : best;
        }

        if (!best!.IsStable && _split.Value.FindTwoLiquids(best.Pair!, known) is { } liquids)
        {
            return ResultOf(liquids);
        }

        best.ThrowIfUnstable();
        return ResultOf(best.Pair!);
    }

    private FlashResult ResultOf(UniformPhase stable, double pressure)
    {
        ThrowIfLiquidIsMissing(stable, pressure);
        return FlashResult.Of(stable, pressure, NameOf(stable));
    }

    private FlashResult ResultOf(PhasePair pair)
    {
        EquilibriumCheck.ThrowIfWrong(pair, _feed);
        ThrowIfLiquidIsMissing(pair.Vapour, pair.Pressure);
        return FlashResult.Of(pair);
    }

    /// <summary>Refuses a gas out of which a component should condense, if the equation has no liquid for it.</summary>
    private void ThrowIfLiquidIsMissing(UniformPhase phase, double pressure)
    {
        if (NameOf(phase) != Phase.Gas)
        {
            return;
        }

        for (int i = 0; i < phase.Fractions.Length; i++)
        {
            if (_volatility.Value.LacksLiquid(i, phase.Temperature, phase.Fractions[i] * pressure))
            {
                throw new SolutionNotFoundException(
                    $"At {phase.Temperature} K, far below its freezing point, the equation of {_equation.Components[i]} has no "
                    + $"liquid at all. So it cannot be told whether the gas is stable. The gas is calculated if this phase is "
                    + $"imposed.");
            }
        }
    }
}
