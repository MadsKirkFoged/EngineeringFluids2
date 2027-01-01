using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.IdealCurves;

/// <summary>Follows an <see cref="IdealCurve"/> from a thin gas to a dense fluid.</summary>
/// <remarks>
/// <para>
/// In terms of temperature and density, each condition is a short sum of derivatives of the residual Helmholtz energy, and no
/// phase has to be found. So the curve is followed in the diagram of ln T and ln rho. The next point is where a small circle
/// around the last one crosses the curve. This also works where the curve turns back.
/// </para>
/// <para>
/// The curve ends where the fluid would split into liquid and vapour, or at another limit of <see cref="IdealCurveRange"/>. The
/// steps become shorter there, so the last point lies next to the limit.
/// </para>
/// </remarks>
/// <param name="equation">The equation of state.</param>
/// <param name="range">Where the curve ends.</param>
/// <param name="curve">Which curve.</param>
internal sealed class IdealCurveTracer(EquationOfState equation, IdealCurveRange range, IdealCurve curve)
{
    /// <summary>Radius of the circle: temperature and density change by 5 % at most.</summary>
    private const double LongestStep = 0.05;

    private const double ShortestStep = 1e-4;

    private const int MostPoints = 2_000;

    /// <summary>The direction in which only the density rises. At 0, only the temperature rises.</summary>
    private const double RisingDensity = Math.PI / 2;

    /// <summary>
    /// Largest change of the direction in one step. The curve of a real fluid is smooth. The Joule inversion curve of R123
    /// turns by 90° at 334 K and 3 times the critical density, and all that follows is an artefact of the equation.
    /// </summary>
    private const double SharpestTurn = Math.PI / 3;

    /// <summary>All points, beginning with that of the lowest pressure.</summary>
    /// <exception cref="SolutionNotFoundException">There is no such curve.</exception>
    public IReadOnlyList<IdealCurvePoint> Trace()
    {
        IdealCurvePoint now = FindStart();
        if (!range.Contains(now))
        {
            throw new SolutionNotFoundException(
                $"There is no curve of the kind {curve}. A thin gas would meet its condition at {now.Temperature} K, but at this "
                + $"temperature and {now.Pressure} Pa the model has no stable gas.");
        }

        List<IdealCurvePoint> points = [now];
        double direction = RisingDensity;
        while (points.Count < MostPoints && StepFrom(now, direction) is { } step && !IsThinnerThanStart(step.Point))
        {
            (now, direction) = step;
            points.Add(now);
        }

        return points;

        // A curve leads from a thin gas to a dense fluid. One that returns to the thin gas follows an artefact of the equation, and
        // would never end.
        bool IsThinnerThanStart(IdealCurvePoint point) => point.MolarDensity < points[0].MolarDensity;
    }

    /// <summary>Goes away from the critical temperature at a low pressure until the condition is met.</summary>
    /// <remarks>
    /// Each condition is negative in a cold gas, where the molecules attract each other. If it is already positive, the curve
    /// begins at a lower temperature. This happens in a mixture with a few heavy molecules, whose critical temperature is much
    /// higher than that of the others.
    /// </remarks>
    private IdealCurvePoint FindStart()
    {
        const double LowPressure = 1e5; // Pa, as in the original
        const double Step = 1.1;
        const double HighestTemperature = 100; // Multiple of the critical one
        double DensityAt(double temperature) => LowPressure / (equation.GasConstant * temperature);
        double Condition(double temperature) => ConditionAt(temperature, DensityAt(temperature));

        double critical = range.CriticalTemperature;
        double value = Condition(critical);
        (double factor, double lowest) = value > 0 ? (1 / Step, range.MinimumTemperature) : (Step, 0);
        for (double last = critical; last > lowest && last < HighestTemperature * critical; last *= factor)
        {
            double next = Condition(last * factor);
            if (value * next <= 0)
            {
                double temperature = BracketedRoot.Brent(Condition, last, last * factor).Require("the start of the curve");
                return PointAt(temperature, DensityAt(temperature));
            }

            value = next;
        }

        throw new SolutionNotFoundException(
            $"The equation of state has no curve of the kind {curve}. Neither below the critical temperature nor up to "
            + $"{HighestTemperature} times this temperature does a thin gas meet its condition.");
    }

    /// <summary>Goes one step. Returns null at the end of the curve.</summary>
    private (IdealCurvePoint Point, double Direction)? StepFrom(IdealCurvePoint from, double direction)
    {
        for (double distance = LongestStep; distance > ShortestStep; distance /= 2)
        {
            if (Cross(from, direction, distance) is { } next)
            {
                if (Math.Abs(next.Direction - direction) > SharpestTurn)
                {
                    return null;
                }

                if (range.Contains(next.Point))
                {
                    return next;
                }
            }
        }

        return null;
    }

    /// <summary>Returns where a circle crosses the curve, next to the direction in which the curve came.</summary>
    private (IdealCurvePoint Point, double Direction)? Cross(IdealCurvePoint center, double direction, double radius)
    {
        const int Sectors = 6;
        const double Sector = Math.PI / 2 / Sectors;
        for (int i = 0; i < Sectors; i++)
        {
            foreach (double side in (ReadOnlySpan<double>)[1, -1])
            {
                double near = direction + side * i * Sector;
                double far = near + side * Sector;
                if (Condition(near) * Condition(far) <= 0)
                {
                    double angle = BracketedRoot.Brent(Condition, Math.Min(near, far), Math.Max(near, far))
                        .Require("the next point of the curve");
                    (double temperature, double density) = At(angle);
                    return (PointAt(temperature, density), angle);
                }
            }
        }

        return null;

        double Condition(double angle)
        {
            (double temperature, double density) = At(angle);
            return ConditionAt(temperature, density);
        }

        (double Temperature, double Density) At(double angle) => (
            center.Temperature * Math.Exp(radius * Math.Cos(angle)),
            center.MolarDensity * Math.Exp(radius * Math.Sin(angle)));
    }

    /// <summary>A number that is zero on the curve.</summary>
    private double ConditionAt(double temperature, double density) =>
        ConditionOf(curve, equation.ResidualAt(temperature, density));

    /// <summary>
    /// With Z = 1 + delta·alphar_delta, each condition is a derivative of Z, divided by factors that are never zero.
    /// </summary>
    private static double ConditionOf(IdealCurve curve, HelmholtzDerivatives alpha) => curve switch
    {
        IdealCurve.Ideal => alpha.Delta,
        IdealCurve.Boyle => alpha.Delta + alpha.DeltaDelta,
        IdealCurve.JouleInversion => alpha.DeltaTau,
        IdealCurve.JouleThomsonInversion => alpha.Delta + alpha.DeltaDelta + alpha.DeltaTau,
        _ => throw new ArgumentOutOfRangeException(nameof(curve), curve, "There is no such curve."),
    };

    private IdealCurvePoint PointAt(double temperature, double density) =>
        new(temperature, equation.PressureAt(temperature, density).Pressure, density);
}
