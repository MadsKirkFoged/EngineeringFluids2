namespace CoolPropSharp.Numerics;

/// <summary>A point on the curve y = f(x).</summary>
internal readonly record struct CurvePoint(double X, double Y)
{
    /// <summary>
    /// Estimates where a curve crosses y = 0, by drawing x as a polynomial in y through the given points.
    /// </summary>
    /// <remarks>
    /// Two points give the secant rule, three inverse quadratic and four inverse cubic interpolation. The y values
    /// must all be different; otherwise the result is not finite.
    /// </remarks>
    public static double EstimateRoot(params ReadOnlySpan<CurvePoint> points)
    {
        // Lagrange's formula at y = 0. Distances from the first point are summed instead of positions,
        // because the points lie close together and would lose digits.
        double origin = points[0].X;
        double distance = 0;
        for (int i = 1; i < points.Length; i++)
        {
            double weight = 1;
            for (int j = 0; j < points.Length; j++)
            {
                if (j != i)
                {
                    weight *= points[j].Y / (points[j].Y - points[i].Y);
                }
            }

            distance += weight * (points[i].X - origin);
        }

        return origin + distance;
    }
}
