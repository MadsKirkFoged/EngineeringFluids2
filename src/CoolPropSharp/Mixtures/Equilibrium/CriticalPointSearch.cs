using System.Collections.Immutable;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds the critical points of a mixture: the points of the spinodal at which two phases become identical.
/// </summary>
/// <remarks>
/// The two conditions are those of J. W. Gibbs. They are the same as in R. A. Heidemann and A. M. Khalil, The calculation of
/// critical points, AIChE J. 26 (1980) 769.
/// </remarks>
/// <param name="equation">The equation of the components.</param>
/// <param name="composition">The composition of the mixture.</param>
/// <param name="options">Settings.</param>
internal sealed class CriticalPointSearch(
    IMixtureEquation equation, Composition composition, MixtureOptions options)
{
    private readonly IMixtureAtComposition _mixture = equation.At(composition);

    /// <summary>Finds all critical points in the order of the spinodal.</summary>
    public ImmutableArray<CriticalPoint> FindAll()
    {
        var spinodal = new Spinodal(_mixture);
        ImmutableArray<CriticalPoint>.Builder found = ImmutableArray.CreateBuilder<CriticalPoint>();
        Spinodal.Point? last = null;
        foreach (Spinodal.Point next in spinodal.Follow())
        {
            if (last is not null && last.Asymmetry * next.Asymmetry <= 0 && next.Asymmetry != 0)
            {
                found.Add(CreateCriticalPoint(FindBetween(spinodal, last, next)));
            }

            last = next;
        }

        return found.ToImmutable();
    }

    /// <summary>Finds the point between two others at which the disturbance is symmetric.</summary>
    private static Spinodal.Point FindBetween(Spinodal spinodal, Spinodal.Point first, Spinodal.Point second)
    {
        const double Precision = 1e-12;
        const double Nothing = 1e-9; // Too small to be distinguished from the first point.
        (double direction, double distance) = Spinodal.WayBetween(first, second);
        Spinodal.Point PointAt(double share) => share switch
        {
            < Nothing => first,
            1 => second,
            _ => spinodal.PointAt(first, direction, share * distance)?.Point
                ?? throw new SolutionNotFoundException("The spinodal could not be followed close to a critical point."),
        };
        double root = BracketedRoot
            .Brent(share => PointAt(share).Asymmetry, 0, 1, Precision)
            .Require("a critical point of the mixture");
        return PointAt(root);
    }

    private CriticalPoint CreateCriticalPoint(Spinodal.Point point) =>
        new(point.Temperature, point.Pressure, point.Density, IsStable(point));

    /// <summary>
    /// Whether the mixture stays uniform at a critical point. It may prefer to split into quite different phases.
    /// </summary>
    /// <remarks>
    /// The terms that some equations have for the critical region, for example that of carbon dioxide, leave tiny waves in the
    /// Gibbs energy. A gain that is as small as these does not count.
    /// </remarks>
    private bool IsStable(Spinodal.Point point)
    {
        const double SmallestGain = 1e-7; // in units of R·T
        return point.Pressure > 0
            && (options.AssumeCriticalPointsAreStable
                || new StabilityTest(equation).IsStable(
                    new UniformPhase(_mixture, point.Temperature, point.Pressure, point.Density), SmallestGain));
    }
}
