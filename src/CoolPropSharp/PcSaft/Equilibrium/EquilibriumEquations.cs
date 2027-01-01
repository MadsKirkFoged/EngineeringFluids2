using CoolPropSharp.Numerics;

namespace CoolPropSharp.PcSaft.Equilibrium;

/// <summary>
/// The equations that liquid and vapour of a mixture satisfy, solved together by Newton's method: M. L. Michelsen, Fluid
/// Phase Equilib. 4 (1980) 1.
/// </summary>
/// <remarks>
/// <para>
/// The unknowns are ln K_i of every component that evaporates, ln T, ln p and the quality. The equations say that each of
/// these components has the same fugacity in both phases, and that the amounts add up. Two more equations are free: they
/// say which two quantities are known. The same code therefore finds a state for any pair of them.
/// </para>
/// <para>An ion only occurs in the liquid. It has no K_i and no equation.</para>
/// </remarks>
internal sealed class EquilibriumEquations
{
    private readonly PcSaftEquation _equation;
    private readonly double[] _feed;
    private readonly int[] _volatile;

    /// <param name="equation">The equation of state.</param>
    /// <param name="feed">Mole fractions of both phases together, all positive.</param>
    public EquilibriumEquations(PcSaftEquation equation, double[] feed)
    {
        _equation = equation;
        _feed = feed;
        _volatile = [.. Enumerable.Range(0, feed.Length).Where(i => !equation.Components[i].IsIon)];
    }

    /// <summary>Position of ln T among the unknowns.</summary>
    public int LogTemperature => _volatile.Length;

    /// <summary>Position of ln p among the unknowns.</summary>
    public int LogPressure => _volatile.Length + 1;

    /// <summary>Position of the quality among the unknowns.</summary>
    public int Quality => _volatile.Length + 2;

    /// <summary>
    /// Not an unknown, but it can be specified like one: ln of the density in mol/m³ of both phases together.
    /// </summary>
    public int LogDensity => _volatile.Length + 3;

    /// <summary>The number of unknowns.</summary>
    public int Count => _volatile.Length + 3;

    /// <summary>Returns the unknowns that describe two phases.</summary>
    /// <param name="ratios">K_i of every component.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    public double[] UnknownsOf(double[] ratios, double temperature, double pressure, double quality) =>
        [.. _volatile.Select(i => Math.Log(ratios[i])), Math.Log(temperature), Math.Log(pressure), quality];

    /// <summary>
    /// Solves the equations, starting from an approximate solution. Returns null if that does not succeed.
    /// </summary>
    /// <param name="start">The unknowns of the approximate solution.</param>
    /// <param name="near">Two phases with approximately the right densities, or null.</param>
    /// <param name="known">The quantities that are known.</param>
    public EquilibriumPoint? Solve(double[] start, PhasePair? near, params Specification[] known)
    {
        const double SufficientError = 1e-9;

        if (Evaluate(start, near, known) is not { } point)
        {
            return null;
        }

        bool wasSmall = false;
        for (int i = 0; i < EquilibriumSteps.MostSteps; i++)
        {
            // The last step starts from a point that is already good, so it leaves only rounding errors.
            double error = LargestOf(point.Errors);
            if (error <= SufficientError && wasSmall)
            {
                return point;
            }

            wasSmall = error <= SufficientError;
            if (TryStep(point, known) is not { } next)
            {
                return wasSmall ? point : null;
            }

            point = next;
        }

        return null;
    }

    /// <summary>Returns how fast every unknown changes with a specified quantity, along the solutions.</summary>
    /// <param name="point">A solution.</param>
    /// <param name="known">The specified quantities. The first of them is varied.</param>
    /// <returns>Null where the direction is not defined or cannot be found.</returns>
    public double[]? DirectionAt(EquilibriumPoint point, params Specification[] known)
    {
        var change = new double[Count];
        change[_volatile.Length + 1] = 1;
        return SolveLinear(point, known, change);
    }

    /// <summary>Returns the value of one of the quantities in a point.</summary>
    public double ValueOf(int quantity, double[] unknowns, PhasePair phases) =>
        quantity == LogDensity ? Math.Log(phases.Density) : unknowns[quantity];

    private double[]? SolveLinear(EquilibriumPoint point, Specification[] known, double[] rightSide) =>
        JacobianAt(point, known) is { } jacobian ? LinearSystem.TrySolve(jacobian, rightSide) : null;

    private EquilibriumPoint? TryStep(EquilibriumPoint point, Specification[] known)
    {
        if (SolveLinear(point, known, [.. point.Errors.Select(error => -error)]) is not { } step)
        {
            return null;
        }

        // A long step is only good for its direction.
        const int Halvings = 6;
        double part = Math.Min(1, 1 / LargestOf([.. step.Select((change, i) => change / LongestStepOf(i))]));
        for (int i = 0; i < Halvings; i++)
        {
            double[] unknowns = [.. point.Unknowns.Zip(step, (value, change) => value + part * change)];
            if (Evaluate(unknowns, point.Phases, known) is { } next)
            {
                return next;
            }

            part /= 2;
        }

        return null;
    }

    private double LongestStepOf(int unknown) =>
        unknown < _volatile.Length ? EquilibriumSteps.LongestOfLogRatio
        : unknown == LogTemperature ? EquilibriumSteps.LongestOfLogTemperature
        : unknown == LogPressure ? EquilibriumSteps.LongestOfLogPressure
        : EquilibriumSteps.LongestOfQuality;

    /// <summary>
    /// Calculates both phases and the errors of all equations. Returns null where no phases exist, for example because an
    /// amount would be negative.
    /// </summary>
    private EquilibriumPoint? Evaluate(double[] unknowns, PhasePair? near, Specification[] known)
    {
        double temperature = Math.Exp(unknowns[LogTemperature]);
        double pressure = Math.Exp(unknowns[LogPressure]);
        double quality = unknowns[Quality];
        (double lowest, double highest) = _equation.TemperatureRange;
        if (!(temperature >= lowest && temperature <= highest) || !double.IsFinite(pressure))
        {
            return null;
        }

        var ratios = new double[_feed.Length];
        for (int k = 0; k < _volatile.Length; k++)
        {
            ratios[_volatile[k]] = Math.Exp(unknowns[k]);
        }

        (double[] x, double[] y) = MaterialBalance.Split(_feed, ratios, quality);
        if (!x.All(amount => amount > 0 && double.IsFinite(amount)) || !y.All(double.IsFinite))
        {
            return null;
        }

        double[] liquidFractions = MaterialBalance.Normalise(x);
        double[] vapourFractions = MaterialBalance.Normalise(y);
        UniformPhase? liquid = near is null
            ? new Isotherm(_equation, temperature, liquidFractions).FindLiquid(pressure)
            : UniformPhase.FindNear(_equation, temperature, pressure, liquidFractions, near.Liquid.Density);
        UniformPhase? vapour = near is null
            ? new Isotherm(_equation, temperature, vapourFractions).FindGas(pressure)
            : UniformPhase.FindNear(
                _equation, temperature, pressure, vapourFractions, near.Vapour.Density * pressure / near.Pressure);
        if (liquid is null || vapour is null)
        {
            return null;
        }

        var phases = new PhasePair(liquid, vapour, pressure, quality);
        return new EquilibriumPoint(unknowns, phases, ErrorsOf(unknowns, phases, Math.Log(y.Sum() / x.Sum()), known));
    }

    private double[] ErrorsOf(double[] unknowns, PhasePair phases, double imbalance, Specification[] known)
    {
        var errors = new double[Count];
        for (int k = 0; k < _volatile.Length; k++)
        {
            int i = _volatile[k];
            errors[k] = unknowns[k] + phases.Vapour.EscapingTendencyOf(i) - phases.Liquid.EscapingTendencyOf(i);
        }

        errors[_volatile.Length] = imbalance;
        for (int s = 0; s < known.Length; s++)
        {
            errors[_volatile.Length + 1 + s] = ValueOf(known[s].Quantity, unknowns, phases) - known[s].Value;
        }

        return errors;
    }

    /// <summary>
    /// The change of each error (row) with each unknown (column), from differences. It only guides the search, so that
    /// its small inaccuracy does not matter. Returns null if there are no phases next to this point.
    /// </summary>
    private double[,]? JacobianAt(EquilibriumPoint point, Specification[] known)
    {
        const double SmallStep = 1e-6;
        var jacobian = new double[Count, Count];
        for (int column = 0; column < Count; column++)
        {
            // Away from the ends of the range, beyond which there may be no phases.
            double step = (column == Quality && point.Unknowns[Quality] > 0.5)
                || (column == LogTemperature
                    && Math.Exp(point.Unknowns[column] + SmallStep) > _equation.TemperatureRange.Highest)
                    ? -SmallStep
                    : SmallStep;
            double[] shifted = [.. point.Unknowns];
            shifted[column] += step;
            if (Evaluate(shifted, point.Phases, known)?.Errors is not { } errors)
            {
                return null;
            }

            for (int row = 0; row < Count; row++)
            {
                jacobian[row, column] = (errors[row] - point.Errors[row]) / step;
            }
        }

        return jacobian;
    }

    private static double LargestOf(double[] values) => values.Max(Math.Abs);
}

/// <summary>A quantity whose value is known.</summary>
/// <param name="Quantity">One of the positions that <see cref="EquilibriumEquations"/> names.</param>
/// <param name="Value">Its value.</param>
internal readonly record struct Specification(int Quantity, double Value);

/// <summary>A solution of the equations, or a point on the way to it.</summary>
/// <param name="Unknowns">In the order of <see cref="EquilibriumEquations"/>.</param>
/// <param name="Phases">Both phases.</param>
/// <param name="Errors">What is left of each equation. In a solution all are zero.</param>
internal sealed record EquilibriumPoint(double[] Unknowns, PhasePair Phases, double[] Errors);
