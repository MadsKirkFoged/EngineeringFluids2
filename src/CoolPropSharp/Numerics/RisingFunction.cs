namespace CoolPropSharp.Numerics;

/// <summary>Where the root of a rising function lies.</summary>
internal enum RootPosition
{
    /// <summary>Within the range that was searched.</summary>
    InRange,

    /// <summary>Below the range: the function is positive everywhere in it.</summary>
    BelowRange,

    /// <summary>Above the range: the function is negative everywhere in it.</summary>
    AboveRange,
}

/// <summary>The root of a rising function, or the side of the range on which it must lie.</summary>
/// <param name="Position">Where the root lies.</param>
/// <param name="X">The root, or the end of the range that is closest to it.</param>
internal readonly record struct RisingRoot(RootPosition Position, double X);

/// <summary>
/// Finds the root of a function that rises throughout a range and whose slope is known.
/// </summary>
/// <remarks>
/// <para>
/// Most state calculations have this form. Enthalpy, entropy and internal energy rise with temperature, both at
/// constant pressure and at constant density, because heat capacities are positive.
/// </para>
/// <para>
/// The search takes Newton steps but never leaves the range. The sign at every point that was tried shows on which
/// side the root lies, so a step that would leave the remaining interval, or that gains too little, is replaced by
/// its middle. This is the safeguarded method of W. H. Press et al., Numerical Recipes (2007), section 9.4.
/// </para>
/// </remarks>
internal static class RisingFunction
{
    private const int MaximumEvaluations = 200;

    /// <summary>Numbers whose relative distance is not larger than this are neighbours in double precision.</summary>
    private const double Rounding = 4 * DoublePrecision.MachineEpsilon;

    /// <param name="function">
    /// Returns the value and the slope. The value may be infinite where only its sign is known.
    /// </param>
    /// <param name="lower">Start of the range.</param>
    /// <param name="upper">End of the range.</param>
    /// <param name="start">First point to try.</param>
    /// <param name="residualTolerance">
    /// The search ends with the step from a point where the function is not larger than this. Because of that last
    /// step the result is much more accurate than the tolerance suggests.
    /// </param>
    /// <exception cref="SolutionNotFoundException">The function is not a number somewhere in the range.</exception>
    public static RisingRoot FindRoot(
        Func<double, (double Value, double Slope)> function,
        double lower,
        double upper,
        double start,
        double residualTolerance)
    {
        // The root lies between low and high, unless it is outside of the range. A single negative value excludes that
        // it is below the range, and a single positive value that it is above.
        (double low, double high) = (lower, upper);
        (bool mayLieBelow, bool mayLieAbove) = (true, true);

        double x = Math.Clamp(start, lower, upper);
        (double lastStep, double stepBefore) = (double.PositiveInfinity, double.PositiveInfinity);

        for (int i = 0; i < MaximumEvaluations; i++)
        {
            (double value, double slope) = function(x);
            if (double.IsNaN(value))
            {
                throw new SolutionNotFoundException($"The function is not a number at {x}.");
            }

            double newton = x - value / slope;
            if (Math.Abs(value) <= residualTolerance)
            {
                return new RisingRoot(
                    RootPosition.InRange, double.IsFinite(newton) ? Math.Clamp(newton, low, high) : x);
            }

            if (value < 0)
            {
                if (x >= upper)
                {
                    return new RisingRoot(RootPosition.AboveRange, upper);
                }

                (low, mayLieBelow) = (x, false);
            }
            else
            {
                if (x <= lower)
                {
                    return new RisingRoot(RootPosition.BelowRange, lower);
                }

                (high, mayLieAbove) = (x, false);
            }

            bool staysInside = newton > low && newton < high;
            bool gainsEnough = Math.Abs(newton - x) <= stepBefore / 2;
            double next = newton switch
            {
                _ when newton >= upper && mayLieAbove => upper,
                _ when newton <= lower && mayLieBelow => lower,
                _ when staysInside && gainsEnough => newton,
                _ => low + (high - low) / 2,
            };

            if (Math.Abs(next - x) <= Rounding * Math.Abs(x) || high - low <= Rounding * Math.Abs(x))
            {
                return new RisingRoot(RootPosition.InRange, next);
            }

            (stepBefore, lastStep) = (lastStep, Math.Abs(next - x));
            x = next;
        }

        throw new SolutionNotFoundException($"The search did not converge; it ended at {x}.");
    }
}
