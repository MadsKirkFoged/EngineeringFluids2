using CoolPropSharp.Numerics;
using static CoolPropSharp.HumidAir.HumidAirConstants;

namespace CoolPropSharp.HumidAir;

/// <summary>A temperature that is close to the root of a function, and the slope of the function there.</summary>
/// <remarks>
/// Every evaluation of the humid-air model is expensive. A simple model with nearly the same curve gives the start and the first
/// step, so that three evaluations are usually enough.
/// </remarks>
/// <param name="Temperature">In K.</param>
/// <param name="Slope">Change of the function per K.</param>
internal readonly record struct EstimatedRoot(double Temperature, double Slope)
{
    /// <summary>In K. The search ends with a step whose result is at least this exact.</summary>
    private const double AllowedError = 1e-9;

    private const int MaximumEvaluations = 8;

    /// <summary>Finds the root of a simple model, or returns null if there is none between two temperatures.</summary>
    public static EstimatedRoot? Of(Func<double, double> model, double lowest, double highest)
    {
        const double Tolerance = 0.01; // In K. The model itself is less exact than this.
        RootResult root = BracketedRoot.Brent(model, lowest, highest, absoluteTolerance: Tolerance);
        return root.Found ? At(model, root.Root) : null;
    }

    /// <summary>Takes a temperature for the root and calculates the slope of a model there.</summary>
    public static EstimatedRoot At(Func<double, double> model, double temperature)
    {
        const double Step = 0.01; // In K.
        return new EstimatedRoot(temperature, (model(temperature) - model(temperature - Step)) / Step);
    }

    /// <summary>
    /// Finds the root of the accurate function, or returns null if the search leaves a range, does not converge soon or
    /// comes to a point without a value.
    /// </summary>
    /// <param name="function">The accurate function of the temperature.</param>
    /// <param name="lowest">In K.</param>
    /// <param name="highest">In K.</param>
    /// <param name="curvature">
    /// The usual magnitude of half the second derivative divided by the first one, in 1/K. The error of a step along a secant is
    /// this number times the distances of its two points from the root.
    /// </param>
    public double? Refine(Func<double, double> function, double lowest, double highest, double curvature)
    {
        double x = Temperature;
        double value = function(x);
        double step = -value / Slope;
        for (int i = 1; i < MaximumEvaluations && value != 0; i++)
        {
            double next = x + step;
            if (!(next >= lowest && next <= highest))
            {
                return null;
            }

            double nextValue = function(next);
            double nextStep = nextValue == 0 ? 0 : -nextValue * step / (nextValue - value);

            // At 0 °C, where ice melts, all these functions have a step and another slope behind it. So a line only leads to the
            // root if it stays on one side.
            double root = next + nextStep;
            bool isOnOneSide = IsLiquid(x) == IsLiquid(next) && IsLiquid(next) == IsLiquid(root);
            double error = Math.Abs(curvature * (step + nextStep) * nextStep);
            if (isOnOneSide && error <= AllowedError)
            {
                return root >= lowest && root <= highest ? root : null;
            }

            (x, value, step) = (next, nextValue, nextStep);
        }

        return value == 0 ? x : null;

        static bool IsLiquid(double temperature) => temperature > TriplePointTemperature;
    }
}
