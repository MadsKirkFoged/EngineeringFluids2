using System.Collections.Immutable;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>The pressure as a function of density, at one temperature and composition.</summary>
/// <remarks>
/// Where liquid and gas can exist, the pressure first rises with density, then falls, and rises again. A phase can only
/// exist where it rises. The isotherm finds these branches once, and then every density for any pressure.
/// </remarks>
internal sealed class Isotherm
{
    /// <summary>
    /// Packing fractions of a dilute gas. It needs few points, but they must reach far down: in extreme cold, even a very thin
    /// gas is not ideal.
    /// </summary>
    private static readonly double[] s_dilute = [.. Enumerable.Range(0, 44).Select(i => Math.Pow(10, -12 + 0.25 * i))];

    /// <summary>Packing fractions of all other states.</summary>
    private static readonly double[] s_dense =
        [.. Enumerable.Range(0, 27).Select(i => 0.1 + (UniformPhase.HighestPacking - 0.1) * i / 26)];

    public Isotherm(PcSaftEquation equation, double temperature, double[] fractions)
    {
        SegmentChains chains = equation.ChainsAt(temperature, fractions);
        double scale = PcSaftEquation.DensityAtPacking(1, chains);
        UniformPhase PhaseAt(double packing) => new(equation, chains, temperature, packing * scale, fractions);
        UniformPhase[] points = [.. DilutePoints(PhaseAt), .. s_dense.Select(PhaseAt)];
        Branches = FindBranches(InsertHiddenTurningPoints(points));
    }

    /// <summary>All parts on which the pressure rises, in the order of density.</summary>
    public ImmutableArray<IsothermBranch> Branches { get; }

    /// <summary>The highest pressure in Pa that the equation can give.</summary>
    /// <exception cref="SolutionNotFoundException">
    /// The equation gives no pressure at all, because its parameters are impossible.
    /// </exception>
    public double HighestPressure => Branches.IsEmpty
        ? throw new SolutionNotFoundException(
            "The equation gives no meaningful pressure at this temperature. A parameter of a substance is probably wrong.")
        : Branches[^1].HighestPressure;

    /// <summary>Whether liquid and gas are different at this temperature.</summary>
    public bool HasLiquidAndGas => Branches.Length > 1;

    /// <summary>
    /// Whether the equation has no liquid, although a gas cannot be compressed further. This happens in extreme cold: the
    /// pressure is still negative when the molecules fill all the space they can.
    /// </summary>
    public bool LacksLiquid => HasLiquidAndGas && HighestPressure <= 0;

    /// <summary>
    /// Returns the phase with the lowest density at a pressure, if the first branch reaches this pressure.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    public UniformPhase? FindGas(double pressure) => Branches.IsEmpty ? null : Branches[0].FindPhase(pressure);

    /// <summary>
    /// Returns the liquid at a pressure. At low temperatures the equation can have more than two branches: L. Yelash et
    /// al., J. Chem. Phys. 123 (2005) 014908. Then the one with the lowest Gibbs energy is returned.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    public UniformPhase? FindLiquid(double pressure) =>
        PhasesOn(Branches.AsSpan()[(HasLiquidAndGas ? 1 : 0)..], pressure).MinBy(phase => phase.GibbsEnergy);

    /// <summary>
    /// Returns the phase with the lowest Gibbs energy at a pressure, or null if the pressure is too high.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    public UniformPhase? FindStable(double pressure) =>
        PhasesOn(Branches.AsSpan(), pressure).MinBy(phase => phase.GibbsEnergy);

    /// <summary>
    /// The points of the dilute gas in the order of density. Where the gas is nearly ideal, it is even more so at every lower
    /// density, because all deviations begin in proportion to the density or to its square root. No more points are needed there.
    /// </summary>
    private static List<UniformPhase> DilutePoints(Func<double, UniformPhase> phaseAt)
    {
        const double NearlyIdeal = 0.01;
        var points = new List<UniformPhase>();
        for (int i = s_dilute.Length - 1; i >= 0; i--)
        {
            UniformPhase point = phaseAt(s_dilute[i]);
            points.Add(point);
            double idealSlope = PhysicalConstants.Gas * point.Temperature;
            if (Math.Abs(point.CompressibilityFactor - 1) < NearlyIdeal
                && Math.Abs(point.PressureSlope / idealSlope - 1) < NearlyIdeal)
            {
                break;
            }
        }

        points.Reverse();
        return points;
    }

    private static List<UniformPhase> PhasesOn(ReadOnlySpan<IsothermBranch> branches, double pressure)
    {
        var phases = new List<UniformPhase>();
        foreach (IsothermBranch branch in branches)
        {
            if (branch.FindPhase(pressure) is { } phase)
            {
                phases.Add(phase);
            }
        }

        return phases;
    }

    /// <summary>
    /// Close to the critical point the pressure falls only over a short range that can lie between two points. Then the
    /// slope has a minimum there. The minimum is searched, and it is added if the pressure really falls.
    /// </summary>
    private static List<UniformPhase> InsertHiddenTurningPoints(UniformPhase[] points)
    {
        var result = new List<UniformPhase> { points[0] };
        for (int i = 1; i < points.Length; i++)
        {
            bool isMinimum = i + 1 < points.Length
                && points[i].PressureSlope > 0
                && points[i].PressureSlope <= points[i - 1].PressureSlope
                && points[i].PressureSlope <= points[i + 1].PressureSlope;
            UniformPhase? lowest = isMinimum ? FindFallingPoint(points[i - 1], points[i + 1]) : null;
            if (lowest is not null && lowest.Density < points[i].Density)
            {
                result.Add(lowest);
            }

            result.Add(points[i]);
            if (lowest is not null && lowest.Density > points[i].Density)
            {
                result.Add(lowest);
            }
        }

        return result;
    }

    private static UniformPhase? FindFallingPoint(UniformPhase from, UniformPhase to)
    {
        // The slope is known to be positive but small. If it is not small, it has no zero nearby.
        double idealSlope = PhysicalConstants.Gas * from.Temperature;
        double smallest = Math.Min(from.PressureSlope, to.PressureSlope);
        if (smallest > idealSlope)
        {
            return null;
        }

        double density = Minimum.Golden(x => from.WithDensity(x).PressureSlope, from.Density, to.Density);
        UniformPhase lowest = from.WithDensity(density);
        return lowest.PressureSlope < 0 ? lowest : null;
    }

    private static ImmutableArray<IsothermBranch> FindBranches(List<UniformPhase> points)
    {
        var branches = ImmutableArray.CreateBuilder<IsothermBranch>();
        int start = 0;
        while (start < points.Count)
        {
            int end = start;
            while (end < points.Count && points[end].PressureSlope > 0)
            {
                end++;
            }

            // A branch needs two points, and one of them can be the turning point at its start or end.
            if (end > start && points.Count > 1)
            {
                branches.Add(new IsothermBranch(
                    [.. points[start..end]],
                    before: start > 0 ? points[start - 1] : null,
                    after: end < points.Count ? points[end] : null));
            }

            start = Math.Max(end, start + 1);
        }

        return branches.ToImmutable();
    }
}
