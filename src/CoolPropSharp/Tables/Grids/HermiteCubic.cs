using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Grids;

/// <summary>The polynomial of third degree with given values and slopes at t = 0 and t = 1.</summary>
internal readonly record struct HermiteCubic(double Start, double End, double StartSlope, double EndSlope)
{
    private double Cubic => 2 * (Start - End) + StartSlope + EndSlope;

    private double Square => 3 * (End - Start) - 2 * StartSlope - EndSlope;

    public double At(double t) => ((Cubic * t + Square) * t + StartSlope) * t + Start;

    public double SlopeAt(double t) => (3 * Cubic * t + 2 * Square) * t + StartSlope;

    /// <summary>Returns every t at which the polynomial has a value.</summary>
    public double[] Solve(double value) => RealRoots.OfCubic(Cubic, Square, StartSlope, Start - value);
}
