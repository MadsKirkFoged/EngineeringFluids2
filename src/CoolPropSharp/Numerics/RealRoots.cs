namespace CoolPropSharp.Numerics;

/// <summary>Real roots of polynomials of degree two and three, in ascending order.</summary>
/// <remarks>
/// A double root is a borderline case: rounding decides whether it is returned twice, as two nearly equal roots,
/// or not at all.
/// </remarks>
internal static class RealRoots
{
    /// <summary>Real roots of a x^3 + b x^2 + c x + d = 0. Leading coefficients may be zero.</summary>
    /// <remarks>
    /// The closed formulas lose digits when the roots differ much in size, as the compressibility factors of liquid
    /// and gas do at low pressure. So only the root of largest magnitude is taken from them. The other two solve the
    /// quadratic equation that remains after dividing that root out.
    /// </remarks>
    public static double[] OfCubic(double a, double b, double c, double d)
    {
        if (a == 0)
        {
            return OfQuadratic(b, c, d);
        }

        (b, c, d) = (b / a, c / a, d / a);
        double root = FarthestFromZero(b, c, d, out bool isOnlyRoot);
        if (isOnlyRoot)
        {
            return [root];
        }

        if (root == 0)
        {
            return [0, 0, 0];
        }

        double remainingConstant = -d / root;
        double remainingSlope = (remainingConstant - c) / root;
        double[] roots = [root, .. OfQuadratic(1, remainingSlope, remainingConstant)];
        Array.Sort(roots);
        return roots;
    }

    /// <summary>The real root of x^3 + b x^2 + c x + d = 0 that lies farthest from zero.</summary>
    /// <param name="b">Coefficient of x^2.</param>
    /// <param name="c">Coefficient of x.</param>
    /// <param name="d">The constant.</param>
    /// <param name="isOnlyRoot">Whether there is no other real root.</param>
    public static double FarthestFromZero(double b, double c, double d, out bool isOnlyRoot)
    {
        // With x = shift + t the quadratic term vanishes: t^3 + 3 p t + 2 q = 0.
        double shift = -b / 3;
        double p = (c / 3) - (shift * shift);
        double q = (d + (shift * (c - (2 * shift * shift)))) / 2;

        isOnlyRoot = (p * p * p) + (q * q) > 0;
        if (isOnlyRoot)
        {
            return Refine(shift + OnlyRootOfDepressedCubic(p, q), b, c, d);
        }

        (double lowest, double highest) = OuterRootsOfDepressedCubic(p, q);
        double farthest = Math.Abs(shift + lowest) > Math.Abs(shift + highest) ? shift + lowest : shift + highest;
        return farthest == 0 ? 0 : Refine(farthest, b, c, d);
    }

    /// <summary>Real roots of a x^2 + b x + c = 0. Leading coefficients may be zero.</summary>
    public static double[] OfQuadratic(double a, double b, double c)
    {
        if (a == 0)
        {
            return b == 0 ? [] : [-c / b];
        }

        double discriminant = (b * b) - (4 * a * c);
        if (discriminant < 0)
        {
            return [];
        }

        // Adding two numbers of the same sign avoids the cancellation in the textbook formula.
        double sum = -(b + Math.CopySign(Math.Sqrt(discriminant), b)) / 2;
        if (sum == 0)
        {
            return [0, 0];
        }

        double[] roots = [sum / a, c / sum];
        Array.Sort(roots);
        return roots;
    }

    /// <summary>The real root of t^3 + 3 p t + 2 q = 0 when p^3 + q^2 is positive (Cardano's formula).</summary>
    private static double OnlyRootOfDepressedCubic(double p, double q)
    {
        double u = -Math.CopySign(Math.Cbrt(Math.Abs(q) + Math.Sqrt((p * p * p) + (q * q))), q);
        return u - (p / u);
    }

    /// <summary>
    /// The lowest and highest root of t^3 + 3 p t + 2 q = 0 when p^3 + q^2 is not positive (Viete's formula).
    /// </summary>
    private static (double Lowest, double Highest) OuterRootsOfDepressedCubic(double p, double q)
    {
        if (p == 0)
        {
            return (0, 0);
        }

        double radius = Math.Sqrt(-p);
        double angle = Math.Acos(Math.Clamp(-q / (radius * radius * radius), -1, 1)) / 3;
        return (2 * radius * Math.Cos(angle + (2 * Math.PI / 3)), 2 * radius * Math.Cos(angle));
    }

    /// <summary>Removes the rounding error of a root of x^3 + b x^2 + c x + d with a few Newton steps.</summary>
    private static double Refine(double root, double b, double c, double d)
    {
        const int MaximumSteps = 3;

        double Value(double x) => ((((x + b) * x) + c) * x) + d;

        double residual = Value(root);
        for (int i = 0; i < MaximumSteps && residual != 0; i++)
        {
            double slope = (((3 * root) + (2 * b)) * root) + c;
            double refined = root - (residual / slope);
            double refinedResidual = Value(refined);
            bool isBetter = Math.Abs(refinedResidual) < Math.Abs(residual);
            if (!isBetter)
            {
                break;
            }

            (root, residual) = (refined, refinedResidual);
        }

        return root;
    }
}
