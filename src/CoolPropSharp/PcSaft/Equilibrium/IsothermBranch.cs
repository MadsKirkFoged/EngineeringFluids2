using System.Collections.Immutable;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>A part of an isotherm on which the pressure rises with density.</summary>
/// <remarks>
/// At its ends the pressure turns. These turning points are only searched when they are needed, because most phases lie between
/// the points that are known anyway.
/// </remarks>
/// <param name="points">Points of the branch in the order of density.</param>
/// <param name="before">
/// The next point of the isotherm at a lower density, where the pressure falls. Null for the branch that begins at a density of
/// zero.
/// </param>
/// <param name="after">The next point at a higher density, or null if the isotherm ends with this branch.</param>
internal sealed class IsothermBranch(ImmutableArray<UniformPhase> points, UniformPhase? before, UniformPhase? after)
{
    private UniformPhase? _start;
    private UniformPhase? _end;

    /// <summary>Known points in the order of density. The ends of the branch are not among them.</summary>
    public ImmutableArray<UniformPhase> Points => points;

    /// <summary>The highest pressure of this branch in Pa.</summary>
    public double HighestPressure => End.Pressure;

    /// <summary>The lowest pressure in Pa. For a stretched liquid it is negative.</summary>
    public double LowestPressure => before is null ? 0 : Start.Pressure;

    /// <summary>The turning point with the lowest pressure, or the first point of the isotherm.</summary>
    private UniformPhase Start => _start ??= before is null ? points[0] : FindTurningPoint(before, points[0]);

    /// <summary>The turning point with the highest pressure, or the last point of the isotherm.</summary>
    private UniformPhase End => _end ??= after is null ? points[^1] : FindTurningPoint(points[^1], after);

    /// <summary>Whether a density in mol/m³ belongs to this branch.</summary>
    public bool Contains(double density) =>
        (density >= points[0].Density || before is null || density >= Start.Density)
        && (density <= points[^1].Density || density <= End.Density);

    /// <summary>Returns the phase at a pressure, or null if the branch does not reach it.</summary>
    /// <param name="pressure">In Pa, positive.</param>
    public UniformPhase? FindPhase(double pressure)
    {
        if (pressure < points[0].Pressure)
        {
            return before is null ? FindNearlyIdeal(pressure)
                : pressure >= Start.Pressure ? FindBetween(Start, points[0], pressure)
                : null;
        }

        for (int next = 1; next < points.Length; next++)
        {
            if (pressure <= points[next].Pressure)
            {
                return FindBetween(points[next - 1], points[next], pressure);
            }
        }

        return pressure <= End.Pressure ? FindBetween(points[^1], End, pressure) : null;
    }

    /// <summary>Returns the point between two others at which the slope changes its sign.</summary>
    private static UniformPhase FindTurningPoint(UniformPhase below, UniformPhase above)
    {
        double density = BracketedRoot.Brent(
            x => below.WithDensity(x).PressureSlope, below.Density, above.Density, 1e-13 * above.Density).Root;
        return below.WithDensity(density);
    }

    /// <summary>Finds a phase between two neighbouring points.</summary>
    private static UniformPhase FindBetween(UniformPhase below, UniformPhase above, double pressure)
    {
        if (pressure == below.Pressure || below.Density == above.Density)
        {
            return below;
        }

        double share = (pressure - below.Pressure) / (above.Pressure - below.Pressure);
        double guess = below.Density + (above.Density - below.Density) * share;
        return FindWithin(below, below.Density, above.Density, guess, pressure, Math.Min(below.PressureSlope, above.PressureSlope));
    }

    private UniformPhase FindNearlyIdeal(double pressure)
    {
        const double IdealInAllDigits = 1e-16;
        const double LargestDeviation = 0.02; // Twice that of the first point.
        UniformPhase first = points[0];
        double ideal = pressure / (PhysicalConstants.Gas * first.Temperature);
        UniformPhase phase = first.WithDensity(ideal);
        return Math.Abs(phase.CompressibilityFactor - 1) <= IdealInAllDigits
            ? phase
            : FindWithin(
                first, ideal * (1 - LargestDeviation), first.Density, ideal, pressure, first.PressureSlope);
    }

    /// <param name="phase">Any phase of this isotherm.</param>
    /// <param name="lower">A lower density in mol/m³.</param>
    /// <param name="upper">A higher one.</param>
    /// <param name="guess">Where the search starts.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="slope">A typical slope of the pressure. If it is not positive, the search goes on as long as it can.</param>
    private static UniformPhase FindWithin(
        UniformPhase phase, double lower, double upper, double guess, double pressure, double slope)
    {
        // The search adds another step to a density with this relative error, which makes it exact.
        const double SufficientAccuracy = 1e-10;
        RisingRoot density = RisingFunction.FindRoot(
            x =>
            {
                phase = phase.WithDensity(x);
                return (phase.Pressure - pressure, phase.PressureSlope);
            },
            lower,
            upper,
            guess,
            residualTolerance: SufficientAccuracy * lower * Math.Max(slope, 0));
        return phase.Density == density.X ? phase : phase.WithDensity(density.X);
    }
}
