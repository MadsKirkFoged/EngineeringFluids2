namespace CoolPropSharp.Numerics;

/// <summary>A point at which a function of several variables was evaluated, together with its derivatives.</summary>
internal interface ISmoothPoint
{
    /// <summary>The variables.</summary>
    double[] Position { get; }

    /// <summary>The function.</summary>
    double Value { get; }

    /// <summary>The first derivatives.</summary>
    double[] Gradient { get; }

    /// <summary>The second derivatives.</summary>
    double[,] Hessian { get; }

    /// <summary>
    /// For each variable, the size of a change that matters. In these units a step in every direction counts alike.
    /// </summary>
    double[] Scale { get; }
}

/// <summary>
/// Finds a minimum of a smooth function of several variables. Newton steps lead there, as long as they stay in a region in
/// which the second derivatives are known to describe the function well.
/// </summary>
/// <remarks>
/// <para>
/// This is the trust region method of J. Nocedal and S. J. Wright, Numerical Optimization (2006), chapter 4. The value falls
/// with every step, so the search cannot end at a maximum or a saddle, where Newton's method alone is attracted as well.
/// </para>
/// <para>
/// All variables are positive amounts. A step that would make one negative takes it most of the way to zero instead.
/// </para>
/// </remarks>
internal static class TrustRegion
{
    private const int MaximumSteps = 100;

    /// <summary>A region that has shrunk to this radius does not allow any progress.</summary>
    private const double SmallestRadius = 1e-10;

    /// <summary>
    /// Rounding error of a value that is about 1 or smaller, with some reserve. A step that lowers the value by less cannot be
    /// judged by it. Next to the minimum this is so for steps that still improve the variables, since the value is level there.
    /// </summary>
    private const double Rounding = 1e-13;

    /// <param name="start">Where the search starts.</param>
    /// <param name="evaluate">
    /// Evaluates the function at a new position, given the best point so far, or returns null where it does not exist.
    /// </param>
    /// <param name="isFinished">Whether a point is good enough.</param>
    /// <param name="radius">The length of the longest first step, in the units of <see cref="ISmoothPoint.Scale"/>.</param>
    /// <returns>The best point that was found, which is not the minimum if the search had to give up.</returns>
    public static T Minimise<T>(T start, Func<T, double[], T?> evaluate, Func<T, bool> isFinished, double radius)
        where T : class, ISmoothPoint
    {
        T best = start;
        for (int i = 0; i < MaximumSteps && !isFinished(best); i++)
        {
            var model = new LocalModel(best);
            while (true)
            {
                (double[] step, double length) = model.StepWithin(radius);
                double predicted = model.PredictedChange(step);
                T? next = evaluate(best, Move(best.Position, step));
                if (Math.Abs(predicted) < Rounding * Math.Max(1, Math.Abs(best.Value)))
                {
                    if (next is null || SteepnessOf(next) >= SteepnessOf(best))
                    {
                        return best;
                    }

                    best = next;
                    break;
                }

                if (next is not null && next.Value < best.Value)
                {
                    double quality = (next.Value - best.Value) / predicted;
                    radius = quality switch
                    {
                        < 0.25 => length / 2,
                        > 0.75 => Math.Max(radius, 2 * length),
                        _ => radius,
                    };
                    best = next;
                    break;
                }

                radius = length / 4;
                if (radius < SmallestRadius)
                {
                    return best;
                }
            }
        }

        return best;
    }

    private static double SteepnessOf(ISmoothPoint point) =>
        point.Gradient.Zip(point.Scale, (slope, scale) => Math.Abs(slope * scale)).Max();

    private static double[] Move(double[] position, double[] step)
    {
        const double LargestDecrease = 0.9;
        var moved = new double[position.Length];
        for (int i = 0; i < moved.Length; i++)
        {
            moved[i] = Math.Max(position[i] + step[i], (1 - LargestDecrease) * position[i]);
        }

        return moved;
    }

    /// <summary>The parabola that describes the function near a point, in the units of the scale.</summary>
    private sealed class LocalModel
    {
        private readonly double[] _scale;
        private readonly double[] _gradient;
        private readonly double[,] _hessian;
        private readonly SymmetricEigensystem _axes;

        /// <summary>The slope in the direction of each axis of the parabola.</summary>
        private readonly double[] _slopes;

        public LocalModel(ISmoothPoint point)
        {
            int count = point.Position.Length;
            _scale = point.Scale;
            _gradient = [.. point.Gradient.Zip(_scale, (slope, scale) => slope * scale)];
            double[,] curvature = point.Hessian;
            _hessian = new double[count, count];
            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < count; j++)
                {
                    _hessian[i, j] = curvature[i, j] * _scale[i] * _scale[j];
                }
            }

            _axes = SymmetricEigensystem.Of(_hessian);
            _slopes = new double[count];
            for (int k = 0; k < count; k++)
            {
                for (int i = 0; i < count; i++)
                {
                    _slopes[k] += _axes.Vectors[i, k] * _gradient[i];
                }
            }
        }

        /// <summary>
        /// The Newton step, or if it is too long or leads uphill, the step to the lowest point within the radius. This one is
        /// a Newton step with the same number added to all curvatures.
        /// </summary>
        public (double[] Step, double Length) StepWithin(double radius)
        {
            const double Precision = 1e-4;
            double lowestCurvature = _axes.Values[_axes.Smallest];
            double added = 0;
            if (lowestCurvature <= 0 || LengthWith(0) > radius)
            {
                // The length falls from infinity to zero while the added number rises from the lowest possible one.
                double lower = Math.Max(0, -lowestCurvature);
                double upper = lower + _slopes.Max(Math.Abs) * Math.Sqrt(_slopes.Length) / radius;
                RootResult root = BracketedRoot.Brent(
                    number => radius - LengthWith(number),
                    lower,
                    upper,
                    absoluteTolerance: Precision * (upper - lower),
                    maximumEvaluations: 100);
                added = root.Found ? Math.Max(root.Root, lower + Precision * (upper - lower)) : upper;
            }

            var step = new double[_scale.Length];
            for (int i = 0; i < step.Length; i++)
            {
                for (int k = 0; k < step.Length; k++)
                {
                    step[i] -= _axes.Vectors[i, k] * _slopes[k] / (_axes.Values[k] + added);
                }

                step[i] *= _scale[i];
            }

            return (step, LengthWith(added));
        }

        /// <summary>The change of the function after a step, according to the parabola.</summary>
        public double PredictedChange(double[] step)
        {
            double change = 0;
            for (int i = 0; i < step.Length; i++)
            {
                double scaled = step[i] / _scale[i];
                change += _gradient[i] * scaled;
                for (int j = 0; j < step.Length; j++)
                {
                    change += scaled * _hessian[i, j] * step[j] / _scale[j] / 2;
                }
            }

            return change;
        }

        private double LengthWith(double added)
        {
            double sum = 0;
            for (int k = 0; k < _slopes.Length; k++)
            {
                double part = _slopes[k] / (_axes.Values[k] + added);
                sum += part * part;
            }

            return double.IsNaN(sum) ? double.MaxValue : Math.Min(Math.Sqrt(sum), double.MaxValue);
        }
    }
}
