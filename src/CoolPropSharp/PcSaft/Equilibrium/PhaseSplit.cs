namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>Finds the phases of a mixture at a given temperature and pressure.</summary>
internal sealed class PhaseSplit
{
    private readonly PcSaftEquation _equation;
    private readonly double[] _feed;
    private readonly StabilityTest _stability;
    private readonly Volatility _volatility;

    /// <param name="equation">The equation of state.</param>
    /// <param name="volatility">Estimates for its components.</param>
    /// <param name="feed">Mole fractions of all phases together.</param>
    public PhaseSplit(PcSaftEquation equation, Volatility volatility, double[] feed)
    {
        (_equation, _volatility, _feed) = (equation, volatility, feed);
        Equations = new EquilibriumEquations(equation, feed);
        _stability = new StabilityTest(equation, volatility);
    }

    /// <summary>The equations that two phases satisfy.</summary>
    public EquilibriumEquations Equations { get; }

    /// <summary>Returns the uniform phase if it is stable, and otherwise two phases.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="OutOfRangeException">
    /// The pressure is too high for the equation.</exception>
    /// <exception cref="SolutionNotFoundException">The mixture is not stable, but no other phases were found.
    /// </exception>
    public SplitResult FindAt(double temperature, double pressure)
    {
        var isotherm = new Isotherm(_equation, temperature, _feed);
        if (pressure > isotherm.HighestPressure)
        {
            throw new OutOfRangeException(
                $"The pressure {pressure} Pa is too high: the molecules would have to overlap at {temperature} K.");
        }

        // Ions do not evaporate, so a mixture with ions is a liquid, or its solvent boils.
        if ((_equation.HasIons ? isotherm.FindLiquid(pressure) : isotherm.FindStable(pressure)) is not { } uniform)
        {
            return FindBoilingSolution(temperature, pressure);
        }

        bool isStable = true;
        SplitResult? unstable = null;
        foreach (UniformPhase better in _stability.FindBetterPhases(uniform, pressure))
        {
            isStable = false;
            if (FindPair(uniform, better, pressure) is { } pair)
            {
                SplitResult result = IsStable(pair) ? new SplitResult(null, pair, IsStable: true) : Exchange(pair);
                if (result.IsStable)
                {
                    return result;
                }

                unstable ??= result;
            }
        }

        if (_equation.HasIons && !isStable && unstable is null)
        {
            return FindBoilingSolution(temperature, pressure);
        }

        return isStable ? new SplitResult(uniform, null, IsStable: true)
            : unstable is not null ? unstable
            : FindFromLowerPressure(temperature, pressure) is { } dense ? new SplitResult(null, dense, IsStable(dense))
            : throw new SolutionNotFoundException(
                $"The mixture is not uniform at {temperature} K and {pressure} Pa, but its phases could not be found.");
    }

    /// <summary>
    /// If a third phase would form out of two, it may replace one of them. This happens next to the pressure at which all
    /// three coexist. Returns the unstable pair if no stable one is found.
    /// </summary>
    private SplitResult Exchange(PhasePair unstable)
    {
        foreach (UniformPhase third in _stability.FindBetterPhases(unstable.Liquid, unstable.Pressure))
        {
            foreach (UniformPhase partner in new[] { unstable.Liquid, unstable.Vapour })
            {
                if (FindPair(partner, third, unstable.Pressure) is { } pair && IsStable(pair))
                {
                    return new SplitResult(null, pair, IsStable: true);
                }
            }
        }

        return new SplitResult(null, unstable, IsStable: false);
    }

    /// <summary>
    /// Close to a critical point both phases are almost the same, and a search ends easily with two equal ones.
    /// Therefore it starts at a lower pressure, where they are different, and raises the pressure. Returns null if this
    /// fails.
    /// </summary>
    private PhasePair? FindFromLowerPressure(double temperature, double pressure)
    {
        double[] parts = [0.95, 0.8, 0.5];
        var isotherm = new Specification(Equations.LogTemperature, Math.Log(temperature));
        var target = new Specification(Equations.LogPressure, Math.Log(pressure));
        var line = new EquilibriumLine(Equations, isotherm);
        foreach (double lower in parts.Select(part => part * pressure))
        {
            if (new Isotherm(_equation, temperature, _feed).FindStable(lower) is not { } uniform)
            {
                continue;
            }

            foreach (UniformPhase better in _stability.FindBetterPhases(uniform, lower))
            {
                if (FindPair(uniform, better, lower) is { } pair
                    && SolveAgain(pair, isotherm, new Specification(Equations.LogPressure, Math.Log(lower))) is { } start
                    && line.FindFrom(start, target) is { Quality: >= 0 and <= 1 } found)
                {
                    return found;
                }
            }
        }

        return null;
    }

    /// <summary>Turns two phases into a point from which a line can start.</summary>
    private EquilibriumPoint? SolveAgain(PhasePair pair, params Specification[] known)
    {
        double[] ratios = RatiosOf(i => pair.Vapour.Fractions[i] / pair.Liquid.Fractions[i]);
        return Equations.Solve(
            Equations.UnknownsOf(ratios, pair.Temperature, pair.Pressure, pair.Quality), pair, known);
    }

    /// <summary>
    /// Starts with a boiling liquid and lets it evaporate at constant temperature, until the pressure or the density
    /// has the wanted value. Returns null if this way does not lead there.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="target">What the wanted state is known by.</param>
    public PhasePair? FindByEvaporation(double temperature, Specification target)
    {
        var quality = new Specification(Equations.Quality, 0);
        var isotherm = new Specification(Equations.LogTemperature, Math.Log(temperature));
        try
        {
            var bubbleCurve = new QualityLine(_equation, _volatility, _feed, quality.Value);
            PhasePair boiling = bubbleCurve.FindAtTemperature(temperature).First();
            return SolveAgain(boiling, isotherm, quality) is { } start
                && new EquilibriumLine(Equations, isotherm).FindFrom(start, target) is { Quality: >= 0 and <= 1 } pair
                    ? pair
                    : null;
        }
        catch (SolutionNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// Finds two phases with a quality where liquid and vapour are not stable, because the liquid separates into two. Then
    /// the wanted state can consist of both liquids, under a higher pressure or at a lower temperature. Returns null if it
    /// is not found.
    /// </summary>
    /// <param name="unstable">The liquid and the vapour.</param>
    /// <param name="known">Their temperature or their pressure, whichever is given.</param>
    public PhasePair? FindTwoLiquids(PhasePair unstable, Specification known)
    {
        double[] pressureFactors = [1.05, 1.2, 1.5, 2, 4, 10];
        double[] temperatureFactors = [0.99, 0.97, 0.94, 0.9, 0.8];
        bool isPressureKnown = known.Quantity == Equations.LogPressure;
        var line = new EquilibriumLine(Equations, known);
        var target = new Specification(Equations.Quality, unstable.Quality);
        foreach (double factor in isPressureKnown ? temperatureFactors : pressureFactors)
        {
            double temperature = unstable.Temperature * (isPressureKnown ? factor : 1);
            double pressure = unstable.Pressure * (isPressureKnown ? 1 : factor);
            if (FollowStablePair(temperature, pressure, line, target) is { } found && IsStable(found))
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    /// Follows a line from the stable phases at a temperature and a pressure to a wanted state. Returns null if this way does not
    /// lead there.
    /// </summary>
    private PhasePair? FollowStablePair(double temperature, double pressure, EquilibriumLine line, Specification target)
    {
        try
        {
            return FindAt(temperature, pressure) is { IsStable: true, Pair: { } pair }
                && SolveAgain(pair, line.Known, new Specification(Equations.Quality, pair.Quality)) is { } start
                    ? line.FindFrom(start, target)
                    : null;
        }
        catch (SolutionNotFoundException)
        {
            // The line can go on into extreme cold, where the hydrogen bonds cannot be calculated. That is not why the wanted state is
            // missing, so it must not become the message.
            return null;
        }
    }

    /// <summary>
    /// Finds the phases of a solution of ions at a pressure so low that it cannot stay liquid. The solvent evaporates
    /// until the solution that is left has the vapour pressure that is wanted.
    /// </summary>
    private SplitResult FindBoilingSolution(double temperature, double pressure) =>
        FindByEvaporation(temperature, new Specification(Equations.LogPressure, Math.Log(pressure))) is { } pair
            ? new SplitResult(null, pair, IsStable: true)
            : throw new SolutionNotFoundException(
                $"No solution with vapour was found at {temperature} K and {pressure} Pa. At a low pressure all of the "
                + $"solvent evaporates and only salt is left, which cannot be calculated.");

    /// <summary>Whether two phases in equilibrium are all that the mixture forms, so there is no third one.</summary>
    public bool IsStable(PhasePair pair) => _stability.IsStable(pair.Liquid, pair.Pressure);

    /// <summary>
    /// Finds two phases in equilibrium, starting from a phase that a mixture would form. Returns null if there are none.
    /// </summary>
    private PhasePair? FindPair(UniformPhase uniform, UniformPhase better, double pressure)
    {
        const int MostSubstitutions = 300;
        const int SubstitutionsBeforeNewton = 10;

        double temperature = uniform.Temperature;
        (UniformPhase liquid, UniformPhase vapour) = uniform.PackingFraction > better.PackingFraction
            ? (uniform, better)
            : (better, uniform);
        double[] ratios = RatiosOf(i => vapour.Fractions[i] / liquid.Fractions[i]);
        for (int step = 1; step <= MostSubstitutions; step++)
        {
            if (MaterialBalance.FindQuality(_feed, ratios) is not { } quality)
            {
                return null;
            }

            (double[] x, double[] y) = MaterialBalance.Split(_feed, ratios, quality);
            UniformPhase? nextLiquid = FindPhase(liquid, MaterialBalance.Normalise(x), pressure);
            UniformPhase? nextVapour = FindPhase(vapour, MaterialBalance.Normalise(y), pressure);
            if (nextLiquid is null || nextVapour is null)
            {
                return null;
            }

            (liquid, vapour) = (nextLiquid, nextVapour);
            ratios = RatiosOf(i =>
                Math.Exp(liquid.EscapingTendencyOf(i) - vapour.EscapingTendencyOf(i)));
            if (step % SubstitutionsBeforeNewton == 0
                && Equations.Solve(
                    Equations.UnknownsOf(ratios, temperature, pressure, quality),
                    new PhasePair(liquid, vapour, pressure, quality),
                    new Specification(Equations.LogTemperature, Math.Log(temperature)),
                    new Specification(Equations.LogPressure, Math.Log(pressure))) is { } point
                && IsRealSplit(point))
            {
                return point.Phases;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns K_i for every component. Ions stay where the solvent is. An ion in the lighter phase would need an
    /// infinite ratio, but the lighter phase of a mixture with ions is always the vapour or a second liquid without
    /// them.
    /// </summary>
    private double[] RatiosOf(Func<int, double> ratioOf)
    {
        var ratios = new double[_feed.Length];
        for (int i = 0; i < ratios.Length; i++)
        {
            ratios[i] = _equation.Components[i].IsIon ? 0 : ratioOf(i);
        }

        return ratios;
    }

    private UniformPhase? FindPhase(UniformPhase last, double[] fractions, double pressure) =>
        UniformPhase.FindNear(_equation, last.Temperature, pressure, fractions, last.Density)
        ?? new Isotherm(_equation, last.Temperature, fractions).FindStable(pressure);

    private bool IsRealSplit(EquilibriumPoint point)
    {
        const double SmallestDifference = 1e-6;
        double excess = point.Phases.Liquid.PackingFraction - point.Phases.Vapour.PackingFraction;
        return point.Phases.Quality is >= 0 and <= 1
            && excess > 0
            && (excess > SmallestDifference
                || point.Unknowns.Take(Equations.LogTemperature).Any(ratio => Math.Abs(ratio) > SmallestDifference));
    }
}

/// <summary>What a mixture does at a temperature and a pressure: it stays uniform, or it separates.</summary>
/// <param name="Uniform">The uniform phase, or null.</param>
/// <param name="Pair">Two phases in equilibrium, or null.</param>
/// <param name="IsStable">False if the mixture forms more phases than these.</param>
internal sealed record SplitResult(UniformPhase? Uniform, PhasePair? Pair, bool IsStable)
{
    /// <summary>In mol/m³, of all phases together.</summary>
    public double Density => Uniform?.Density ?? Pair!.Density;

    /// <exception cref="SolutionNotFoundException">There are more than two phases.</exception>
    public void ThrowIfUnstable()
    {
        if (!IsStable)
        {
            throw new SolutionNotFoundException(
                $"The mixture separates into more than two phases at {Pair!.Temperature:G8} K and {Pair.Pressure:G8} Pa, "
                + $"but only two can be calculated. With temperature and pressure or density, the uniform mixture is "
                + $"calculated if a phase is imposed.");
        }
    }
}
