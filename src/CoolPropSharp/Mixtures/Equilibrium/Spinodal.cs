using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// The curve in the diagram of temperature and density on which a uniform mixture becomes unstable against small
/// disturbances. Critical points lie on it.
/// </summary>
/// <remarks>
/// <para>
/// A small disturbance changes the amounts in a small volume by Delta n_i. The Helmholtz energy rises for every disturbance as
/// long as the matrix <see cref="PartialProperties.LogFugacityPerAmount"/> has no negative eigenvalue. On the spinodal, the
/// smallest one is zero, and its eigenvector is the disturbance that begins to grow.
/// </para>
/// <para>
/// The curve is followed in small steps. The next point is where a circle around the last one crosses the curve. On one side
/// the mixture is stable, and on the other side it is not, so this crossing cannot be missed. Multi-fluid equations have more
/// such curves between gas and liquid, which mean nothing. So the crossing is approached from the stable side.
/// </para>
/// </remarks>
internal sealed class Spinodal
{
    /// <summary>
    /// The units in which steps are measured, for ln T and ln rho. They are chosen so that the curve looks round.
    /// </summary>
    private const double UnitOfTemperature = 0.025;

    private const double UnitOfDensity = 0.025;

    private readonly IMixtureAtComposition _mixture;
    private readonly double _reducingTemperature;
    private readonly double _reducingDensity;

    /// <param name="mixture">The equation for the composition of the mixture.</param>
    public Spinodal(IMixtureAtComposition mixture)
    {
        _mixture = mixture;
        _reducingTemperature = mixture.Equation.ReducingTemperature;
        _reducingDensity = mixture.Equation.ReducingDensity;
    }

    /// <summary>
    /// The points of the curve from a low density to a high one. Each one is close to the one before.
    /// </summary>
    /// <returns>The points, or nothing if the mixture is stable at the density at which the search starts.</returns>
    public IEnumerable<Point> Follow()
    {
        const double HighestPressure = 500e6; // Pa
        const int MostPoints = 1000;
        SpinodalStart limits = _mixture.SpinodalStart;
        if (FindStart() is not { } now)
        {
            yield break;
        }

        const double RisingDensity = 0;
        double direction = RisingDensity;
        for (int i = 0; i < MostPoints; i++)
        {
            yield return now;
            bool isEnd = now.Pressure > HighestPressure
                || now.Density > limits.HighestDelta * _reducingDensity
                || now.Temperature < _reducingTemperature / limits.HighestTau;
            if (isEnd || StepFrom(now, direction) is not { } step)
            {
                yield break;
            }

            (now, direction) = step;
        }
    }

    /// <summary>
    /// The point of the curve at a certain distance from another one.
    /// </summary>
    /// <param name="from">A point of the curve.</param>
    /// <param name="direction">The approximate direction as an angle. At 0 only the density rises.</param>
    /// <param name="distance">The distance in units of steps.</param>
    /// <returns>The point and its direction, or null if the curve turns too sharply.</returns>
    public (Point Point, double Direction)? PointAt(Point from, double direction, double distance)
    {
        const double WidestTurn = Math.PI / 2;
        const double Sector = Math.PI / 12;
        const double Precision = 1e-13;
        double Stability(double angle) => SmallestEigenvalueOf(At(angle));

        // Usually the curve goes straight on. Otherwise the search starts on the stable side.
        double angle = direction + Sector / 2;
        double stability = Stability(angle);
        if (stability <= 0)
        {
            angle = direction + WidestTurn;
            stability = Stability(angle);
        }

        while (stability > 0 && angle > direction - WidestTurn)
        {
            double nextAngle = angle - Sector;
            double next = Stability(nextAngle);
            if (next <= 0)
            {
                double root = BracketedRoot.Brent(
                    Stability, new CurvePoint(nextAngle, next), new CurvePoint(angle, stability), Precision).Root;
                return (CreatePoint(At(root), from), root);
            }

            (angle, stability) = (nextAngle, next);
        }

        return null;

        (double Temperature, double Density) At(double angle) => (
            from.Temperature * Math.Exp(distance * UnitOfTemperature * Math.Sin(angle)),
            from.Density * Math.Exp(distance * UnitOfDensity * Math.Cos(angle)));
    }

    /// <summary>The direction and the distance from one point to another one.</summary>
    public static (double Direction, double Distance) WayBetween(Point from, Point to)
    {
        double up = Math.Log(to.Temperature / from.Temperature) / UnitOfTemperature;
        double right = Math.Log(to.Density / from.Density) / UnitOfDensity;
        return (Math.Atan2(up, right), Math.Sqrt(up * up + right * right));
    }

    /// <summary>
    /// Goes one step. It is shorter where the curve turns sharply, or where another kind of disturbance begins to grow. With
    /// too long steps, it would not be known in which direction the new one points, and the straight line between two points
    /// would lead away from the curve. Only a corner cannot be made round by shorter steps.
    /// </summary>
    private (Point Point, double Direction)? StepFrom(Point from, double direction)
    {
        const double Shortest = 1e-3;
        const double SmallestSimilarity = 0.9;
        const double LargestTurn = Math.PI / 4;
        (Point Point, double Direction)? aroundCorner = null;
        for (double distance = 1; distance > Shortest; distance /= 2)
        {
            if (PointAt(from, direction, distance) is { } next && next.Point.SimilarityTo(from) > SmallestSimilarity)
            {
                if (Math.Abs(next.Direction - direction) < LargestTurn)
                {
                    return next;
                }

                aroundCorner ??= next;
            }
        }

        return aroundCorner;
    }

    /// <summary>Goes down with the temperature at a low density until the mixture becomes unstable.</summary>
    private Point? FindStart()
    {
        const double Cooling = 1.05;
        SpinodalStart start = _mixture.SpinodalStart;
        double density = start.Delta * _reducingDensity;
        double lowest = _reducingTemperature / start.HighestTau;
        double temperature = _reducingTemperature / start.Tau;
        while (SmallestEigenvalueOf((temperature, density)) < 0)
        {
            temperature *= Cooling;
        }

        while (temperature > lowest && SmallestEigenvalueOf((temperature / Cooling, density)) > 0)
        {
            temperature /= Cooling;
        }

        RootResult root = BracketedRoot.Brent(
            candidate => SmallestEigenvalueOf((candidate, density)), temperature / Cooling, temperature);
        return root.Found ? CreatePoint((root.Root, density), previous: null) : null;
    }

    private double SmallestEigenvalueOf((double Temperature, double Density) condition)
    {
        SymmetricEigensystem axes = AxesAt(condition.Temperature, condition.Density);
        return axes.Values[axes.Smallest];
    }

    /// <summary>
    /// The eigenvalues and eigenvectors of the matrix with the elements sqrt(x_i·x_j)·L_ij. This makes components of all
    /// amounts equally important. The matrix of an ideal gas has only ones on its diagonal.
    /// </summary>
    private SymmetricEigensystem AxesAt(double temperature, double density)
    {
        double[,] matrix = new PartialProperties(_mixture, temperature, density, CompositionOrder.Second)
            .LogFugacityPerAmount();
        for (int i = 0; i < _mixture.Composition.Count; i++)
        {
            for (int j = 0; j < _mixture.Composition.Count; j++)
            {
                matrix[i, j] *= Math.Sqrt(_mixture.Composition[i] * _mixture.Composition[j]);
            }
        }

        return SymmetricEigensystem.Of(matrix);
    }

    /// <param name="condition">Temperature and density.</param>
    /// <param name="previous">
    /// The last point. The sign of an eigenvector is arbitrary, and with this it does not change along the curve.
    /// </param>
    private Point CreatePoint((double Temperature, double Density) condition, Point? previous)
    {
        SymmetricEigensystem axes = AxesAt(condition.Temperature, condition.Density);
        double[] axis = axes.Vector(axes.Smallest);
        var point = new Point(_mixture, condition.Temperature, condition.Density, axis);
        return previous is not null && point.SimilarityTo(previous) < 0
            ? new Point(_mixture, condition.Temperature, condition.Density, [.. axis.Select(part => -part)])
            : point;
    }

    /// <summary>A point of the spinodal.</summary>
    /// <param name="mixture">The equation for the composition of the mixture.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="axis">
    /// The eigenvector that belongs to the smallest eigenvalue. The disturbance that begins to grow here consists of the
    /// amounts Delta n_i, its elements multiplied by sqrt(x_i).
    /// </param>
    public sealed class Point(IMixtureAtComposition mixture, double temperature, double density, double[] axis)
    {
        private readonly double[] _axis = axis;

        private readonly Lazy<double> _asymmetry = new(() => AsymmetryOf(
            new PartialProperties(mixture, temperature, density, CompositionOrder.Third).ThirdDerivatives(),
            [.. axis.Select((part, i) => part * Math.Sqrt(mixture.Composition[i]))]));

        public double Temperature => temperature;

        public double Density => density;

        /// <summary>In Pa. It can be negative.</summary>
        public double Pressure => mixture.Equation.PressureAt(temperature, density).Pressure;

        /// <summary>
        /// The third derivative of the Helmholtz energy in the direction of the disturbance. If it is not zero, the mixture
        /// is already unstable against a larger disturbance of one sign. So a critical point, which is the border of
        /// stability, needs a zero.
        /// </summary>
        public double Asymmetry => _asymmetry.Value;

        /// <summary>The cosine of the angle between the eigenvectors of two points: 1 if they are the same.</summary>
        public double SimilarityTo(Point other) => _axis.Zip(other._axis, (one, two) => one * two).Sum();

        private static double AsymmetryOf(double[,,] third, double[] direction)
        {
            double sum = 0;
            for (int i = 0; i < direction.Length; i++)
            {
                for (int j = 0; j < direction.Length; j++)
                {
                    for (int k = 0; k < direction.Length; k++)
                    {
                        sum += third[i, j, k] * direction[i] * direction[j] * direction[k];
                    }
                }
            }

            return sum;
        }
    }
}
