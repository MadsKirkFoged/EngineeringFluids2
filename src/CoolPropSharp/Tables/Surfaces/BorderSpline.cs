using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Replaces a border that takes long to calculate by a spline through a few of its points.</summary>
internal static class BorderSpline
{
    private const int KnotCount = 64;

    /// <summary>Returns a curve through points of a function.</summary>
    /// <param name="scale">Where the points lie: with equal distances on this scale, from one end to the other.</param>
    /// <param name="function">The function.</param>
    public static BorderCurve Through(AxisScale scale, Func<double, double> function) =>
        NaturalCubicSpline.Through(function, Knots(scale)).At;

    /// <summary>The primary coordinates of the points.</summary>
    public static double[] Knots(AxisScale scale) =>
        Array.ConvertAll([.. NodeLine.Even(KnotCount).Positions], scale.FromUnit);
}
