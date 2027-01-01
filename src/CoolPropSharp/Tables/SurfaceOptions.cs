namespace CoolPropSharp;

/// <summary>
/// How the tables of a <see cref="SurfaceModel"/> are made. The defaults are those of CoolProp 8.1.0.
/// </summary>
/// <remarks>
/// In a fluid string the same options are written as JSON. The name in brackets in each description is that in the text:
/// <c>SVDSBTL&amp;HEOS::Water?{"grid": {"NT": 100, "NR": 400, "rank": 16}, "critical_patch": {"mode": "off"}}</c>.
/// The text can also contain <c>"prebuild": true</c>, which stands for <see cref="SurfaceModel.Prepare"/>.
/// </remarks>
public sealed record SurfaceOptions
{
    /// <summary>The options that are used when nothing else is asked for.</summary>
    public static SurfaceOptions Default { get; } = new();

    /// <summary>
    /// Number of nodes across a region, from its lower to its upper border: from 2 to 100 000. (grid.NT)
    /// </summary>
    public int NodesAcross { get; init; } = 200;

    /// <summary>
    /// Number of nodes along a region, in the direction of pressure or, for density, temperature: from 2 to 100 000.
    /// (grid.NR)
    /// </summary>
    public int NodesAlong { get; init; } = 800;

    /// <summary>
    /// Number of terms into which each table is decomposed. More terms are more accurate, but slower. It cannot exceed
    /// the smaller number of nodes. (grid.rank)
    /// </summary>
    public int Rank { get; init; } = 20;

    /// <summary>
    /// The lowest pressure of the tables in Pa, or null for that of the triple point. A higher one makes better use of
    /// the nodes. It has no effect above 90 % of the critical pressure and on the tables for density and temperature.
    /// (pmin)
    /// </summary>
    public double? MinimumPressure { get; init; }


    /// <summary>What to do close to the critical point. (critical_patch)</summary>
    public CriticalPatchOptions CriticalPatch
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value), $"{nameof(CriticalPatch)} must not be null.");
    } = new();

    /// <exception cref="InvalidTableOptionsException">The options contradict each other or are out of range.</exception>
    internal void Validate()
    {
        const int MinimumNodes = 2;
        const int MaximumNodes = 100_000;
        const long MaximumProduct = 1_000_000;
        const int MaximumRank = 10_000;

        Require(NodesAcross is >= MinimumNodes and <= MaximumNodes && NodesAlong is >= MinimumNodes and <= MaximumNodes,
            $"A table has {MinimumNodes} to {MaximumNodes} nodes in each direction, not {NodesAcross} and {NodesAlong}.");
        Require((long)NodesAcross * NodesAlong <= MaximumProduct,
            $"A table has at most {MaximumProduct} nodes, but {NodesAcross} x {NodesAlong} are more.");
        Require(Rank is >= 1 and <= MaximumRank && Rank <= Math.Min(NodesAcross, NodesAlong),
            $"A table with {NodesAcross} times {NodesAlong} nodes cannot be decomposed into {Rank} terms.");
        Require(MinimumPressure is not { } pressure || (double.IsFinite(pressure) && pressure > 0),
            $"The lowest pressure must be positive, but is {MinimumPressure} Pa.");
        CriticalPatch.Validate();
    }

    internal static void Require(bool condition, InvariantText problem)
    {
        if (!condition)
        {
            throw new InvalidTableOptionsException(problem);
        }
    }
}
