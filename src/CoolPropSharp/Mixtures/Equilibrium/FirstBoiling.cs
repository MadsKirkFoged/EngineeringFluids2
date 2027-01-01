namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds the temperature at which a liquid boils first when it is heated at constant pressure.
/// </summary>
/// <remarks>
/// The pressure of the bubble points often has a maximum before the critical point is reached. Just below this pressure, there
/// are two of them: the usual one, and a warmer one at which the vapour condenses again. A search can end at either of them.
/// Behind the maximum, the pressure falls with rising temperature, and that tells them apart.
/// </remarks>
/// <param name="solver">Solves the equations of the equilibrium.</param>
internal sealed class FirstBoiling(EquilibriumSolver solver)
{
    /// <summary>Follows the bubble points to lower temperatures until the pressure is the same again.</summary>
    /// <param name="found">Liquid with no vapour or a little of it.</param>
    /// <returns>The colder state with the same pressure and quality, or null if there is none.</returns>
    public PhasePair? FindColder(PhasePair found)
    {
        const double SmallStep = 1e-4;
        const double Step = 0.01;
        const int MaximumSteps = 40;
        const double ClearlyRising = 1; // Usual is 5 to 15. The slope changes by much less than this within the small step.
        if (solver.SlopeOfPressure(found) > ClearlyRising)
        {
            return null;
        }

        PhasePair? now = CoolBy(found, SmallStep);
        if (now is null || now.Pressure <= found.Pressure)
        {
            return null;
        }

        for (int i = 0; i < MaximumSteps && now is not null; i++)
        {
            now = CoolBy(now, Step);
            if (now?.Pressure < found.Pressure)
            {
                return AtPressure(now, found.Pressure) is { } colder && colder.Temperature < found.Temperature * (1 - SmallStep)
                    ? colder
                    : null;
            }
        }

        return null;
    }

    /// <summary>Changes the temperature while the quality stays the same.</summary>
    private PhasePair? CoolBy(PhasePair start, double fraction)
    {
        const double SmallestStep = 1e-5;
        double end = start.Temperature * (1 - fraction);
        return Continuation.Follow(start, start.Temperature, end, SmallestStep, (near, temperature) =>
            solver.MoveTo(near, temperature, near.Pressure, near.Quality, near.LogRatios) is { } moved
                ? solver.Solve(moved, solver.LogTemperature, solver.Quality)
                : null);
    }

    private PhasePair? AtPressure(PhasePair near, double pressure) =>
        solver.MoveTo(near, near.Temperature, pressure, near.Quality, near.LogRatios) is { } moved
            ? solver.Solve(moved, solver.LogPressure, solver.Quality)
            : null;
}
