using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using CoolPropSharp.Data;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Helmholtz.Residual;

/// <summary>
/// alpha = sum of n·delta·Distance^b·psi, the terms that reproduce the singular behaviour at the critical point.
/// </summary>
/// <remarks>
/// <para>
/// Used for carbon dioxide (Span and Wagner, J. Phys. Chem. Ref. Data 25 (1996) 1509) and water (Wagner and Pruss,
/// J. Phys. Chem. Ref. Data 31 (2002) 387; IAPWS-95). The publications define
/// </para>
/// <code>
/// theta    = (1 - tau) + A·|delta - 1|^(1/beta)
/// Distance = theta² + B·|delta - 1|^(2a)              (called Delta in the publications)
/// psi      = exp(-C·(delta - 1)² - D·(tau - 1)²)
/// </code>
/// <para>
/// The term is written twice. <see cref="AddTo"/> multiplies series, which is short and gives all derivatives.
/// <see cref="AddUsualTo"/> has a formula for each derivative and takes a fraction of the time, which counts because every
/// search for a density uses it. The unit tests compare both.
/// </para>
/// </remarks>
internal sealed class NonAnalyticTerm(ImmutableArray<NonAnalyticCoefficients> rows) : IHelmholtzTerm
{
    /// <summary>
    /// The derivatives do not exist exactly at tau = 1 or delta = 1. A state closer than this is moved to this
    /// distance. Heat capacities at the critical point depend completely on the number, so it is the one the
    /// original uses: ten times the machine precision.
    /// </summary>
    private const double SmallestDistance = 10 * DoublePrecision.MachineEpsilon;

    /// <summary>
    /// Away from the critical point, for example in all of cold liquid water, psi is so small that the term cannot
    /// change any digit of the sum: exp(-100) = 4e-44. Leaving it out saves about a third of the time.
    /// </summary>
    private const double NegligibleExponent = 100;

    /// <summary>
    /// The same for a fit. The polynomials are accurate to 1e-10, so they do not notice exp(-50) = 2e-22 either.
    /// </summary>
    private const double NegligibleExponentForFit = 50;

    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        tau = MoveAwayFromOne(tau);
        delta = MoveAwayFromOne(delta);

        foreach (ref readonly NonAnalyticCoefficients row in rows.AsSpan())
        {
            if (BellCurveExponent(row, tau, delta) > NegligibleExponent)
            {
                continue;
            }

            TaylorSeries theta = TaylorSeries.OfTau(1 - tau, -1, 0, 0, 0)
                               + PowerOfDistanceToOne(delta, row.A, 1 / row.Beta);
            TaylorSeries distance = theta * theta + PowerOfDistanceToOne(delta, row.B, 2 * row.SmallA);

            TaylorSeries term = distance.Power(row.SmallB)
                              * DeltaTimesBellCurve(delta, row.C)
                              * BellCurve(tau, row.D);
            term.AddTo(ref sum, row.N);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// With H = Distance^b·psi the term is n·delta·H. The derivatives of ln H are short formulas. Those of H follow from them
    /// with the chain rule, and those of the term with the product rule.
    /// <para>
    /// This method is never inlined, and the small ones it calls always are. A logarithm or an exponential takes several times as
    /// long while the upper halves of the 256-bit registers are in use, and the callers use them to add up vectors and to copy
    /// structures. The compiler resets the registers at the start of this method, and with the small methods inside it nothing
    /// uses them again. Without the attributes, a state of water or carbon dioxide can take twice as long.
    /// </para>
    /// </remarks>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void AddUsualTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        tau = MoveAwayFromOne(tau);
        delta = MoveAwayFromOne(delta);
        double logDistanceToOne = Math.Log(Math.Abs(delta - 1));

        foreach (ref readonly NonAnalyticCoefficients row in rows.AsSpan())
        {
            double bellCurveExponent = BellCurveExponent(row, tau, delta);
            if (bellCurveExponent > NegligibleExponent)
            {
                continue;
            }

            DerivativesByDelta theta = DerivativesByDelta.OfPower(delta - 1, logDistanceToOne, row.A, 1 / row.Beta)
                .Plus(1 - tau);
            DerivativesByDelta distance = theta.Square()
                .Plus(DerivativesByDelta.OfPower(delta - 1, logDistanceToOne, row.B, 2 * row.SmallA));
            double h = Math.Exp(row.SmallB * Math.Log(distance.Value) - bellCurveExponent);

            HelmholtzDerivatives ofLogarithm = DerivativesOfLogarithm(row, theta, distance, tau, delta);
            AddProductWithDelta(ref sum, row.N * h, delta, DerivativesOfExponential(ofLogarithm));
        }
    }

    /// <inheritdoc/>
    /// <remarks>The two powers of |delta - 1| take most of the time, and they are the same at every temperature.</remarks>
    public Func<double, int, double> SlopesAt(double[] deltas)
    {
        var parts = new PartsOfDensity[deltas.Length, rows.Length];
        for (int i = 0; i < deltas.Length; i++)
        {
            for (int row = 0; row < rows.Length; row++)
            {
                parts[i, row] = PartsOfDensity.Of(rows[row], MoveAwayFromOne(deltas[i]));
            }
        }

        return (tau, index) => SlopeAt(MoveAwayFromOne(tau), index, parts);
    }

    /// <summary>
    /// The first derivative by delta, n·H·(1 + delta·(d ln H / d delta)). It is a short form of <see cref="AddUsualTo"/>.
    /// </summary>
    /// <remarks>
    /// The rows are not copied, because that would use the upper halves of the registers. See the other method.
    /// </remarks>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private double SlopeAt(double tau, int index, PartsOfDensity[,] parts)
    {
        double sum = 0;
        ReadOnlySpan<NonAnalyticCoefficients> all = rows.AsSpan();
        for (int i = 0; i < all.Length; i++)
        {
            ref readonly NonAnalyticCoefficients row = ref all[i];
            ref readonly PartsOfDensity part = ref parts[index, i];
            double bellCurveExponent = BellCurveExponent(row, tau, part.Delta);
            if (bellCurveExponent > NegligibleExponentForFit)
            {
                continue;
            }

            double theta = 1 - tau + part.Theta;
            double distance = theta * theta + part.Distance;
            double distanceSlope = 2 * theta * part.ThetaSlope + part.DistanceSlope;
            double h = Math.Exp(row.SmallB * Math.Log(distance) - bellCurveExponent);
            double slopeOfLogarithm = row.SmallB * distanceSlope / distance - 2 * row.C * (part.Delta - 1);
            sum += row.N * h * (1 + part.Delta * slopeOfLogarithm);
        }

        return sum;
    }

    /// <summary>What theta and Distance contain of the density in one row, with the derivatives by delta.</summary>
    /// <param name="Delta">Reduced density.</param>
    /// <param name="Theta">A·|delta - 1|^(1/beta)</param>
    /// <param name="ThetaSlope">Its derivative.</param>
    /// <param name="Distance">B·|delta - 1|^(2a)</param>
    /// <param name="DistanceSlope">Its derivative.</param>
    private readonly record struct PartsOfDensity(
        double Delta, double Theta, double ThetaSlope, double Distance, double DistanceSlope)
    {
        public static PartsOfDensity Of(in NonAnalyticCoefficients row, double delta)
        {
            double x = delta - 1;
            double logarithm = Math.Log(Math.Abs(x));
            DerivativesByDelta theta = DerivativesByDelta.OfPower(x, logarithm, row.A, 1 / row.Beta);
            DerivativesByDelta distance = DerivativesByDelta.OfPower(x, logarithm, row.B, 2 * row.SmallA);
            return new PartsOfDensity(delta, theta.Value, theta.First, distance.Value, distance.First);
        }
    }

    /// <summary>
    /// The usual derivatives of ln H = b·ln(Distance) - C·(delta - 1)² - D·(tau - 1)². The value itself is left out.
    /// </summary>
    /// <remarks>
    /// A name such as d2t1 is the derivative of Distance, twice by delta and once by tau, divided by Distance. The derivatives of
    /// Distance by tau are -2·theta and 2.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static HelmholtzDerivatives DerivativesOfLogarithm(
        in NonAnalyticCoefficients row, in DerivativesByDelta theta, in DerivativesByDelta distance, double tau, double delta)
    {
        double b = row.SmallB;
        double perDistance = 1 / distance.Value;
        double d1 = distance.First * perDistance;
        double d2 = distance.Second * perDistance;
        double d3 = distance.Third * perDistance;
        double d4 = distance.Fourth * perDistance;
        double t1 = -2 * theta.Value * perDistance;
        double d1t1 = -2 * theta.First * perDistance;
        double d2t1 = -2 * theta.Second * perDistance;
        return new HelmholtzDerivatives
        {
            Delta = b * d1 - 2 * row.C * (delta - 1),
            DeltaDelta = b * (d2 - d1 * d1) - 2 * row.C,
            DeltaDeltaDelta = b * (d3 - 3 * d1 * d2 + 2 * d1 * d1 * d1),
            DeltaDeltaDeltaDelta = b * (d4 - 4 * d1 * d3 - 3 * d2 * d2 + 12 * d1 * d1 * d2 - 6 * d1 * d1 * d1 * d1),

            Tau = b * t1 - 2 * row.D * (tau - 1),
            TauTau = b * (2 * perDistance - t1 * t1) - 2 * row.D,

            DeltaTau = b * (d1t1 - d1 * t1),
            DeltaDeltaTau = b * (d2t1 - d2 * t1 - 2 * d1 * d1t1 + 2 * d1 * d1 * t1),
            DeltaTauTau = -2 * b * (perDistance * d1 + t1 * (d1t1 - d1 * t1)),
        };
    }

    /// <summary>The usual derivatives of a function H, divided by H, from those of ln H.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static HelmholtzDerivatives DerivativesOfExponential(in HelmholtzDerivatives log)
    {
        double square = log.Delta * log.Delta;
        double second = square + log.DeltaDelta;
        double tauTau = log.Tau * log.Tau + log.TauTau;
        return new HelmholtzDerivatives
        {
            Delta = log.Delta,
            DeltaDelta = second,
            DeltaDeltaDelta = log.Delta * (square + 3 * log.DeltaDelta) + log.DeltaDeltaDelta,
            DeltaDeltaDeltaDelta = log.Delta * (log.Delta * (square + 6 * log.DeltaDelta) + 4 * log.DeltaDeltaDelta)
                + 3 * log.DeltaDelta * log.DeltaDelta + log.DeltaDeltaDeltaDelta,

            Tau = log.Tau,
            TauTau = tauTau,

            DeltaTau = log.Delta * log.Tau + log.DeltaTau,
            DeltaDeltaTau = second * log.Tau + 2 * log.Delta * log.DeltaTau + log.DeltaDeltaTau,
            DeltaTauTau = log.Delta * tauTau + 2 * log.Tau * log.DeltaTau + log.DeltaTauTau,
        };
    }

    /// <summary>Adds the usual derivatives of factor·delta·H.</summary>
    /// <param name="sum">The running total.</param>
    /// <param name="factor">A constant multiplied by the value of H.</param>
    /// <param name="delta">Reduced density.</param>
    /// <param name="h">The derivatives of H, divided by H.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddProductWithDelta(
        ref HelmholtzDerivatives sum, double factor, double delta, in HelmholtzDerivatives h)
    {
        sum.Value += factor * delta;
        sum.Delta += factor * (delta * h.Delta + 1);
        sum.DeltaDelta += factor * (delta * h.DeltaDelta + 2 * h.Delta);
        sum.DeltaDeltaDelta += factor * (delta * h.DeltaDeltaDelta + 3 * h.DeltaDelta);
        sum.DeltaDeltaDeltaDelta += factor * (delta * h.DeltaDeltaDeltaDelta + 4 * h.DeltaDeltaDelta);
        sum.Tau += factor * delta * h.Tau;
        sum.TauTau += factor * delta * h.TauTau;
        sum.DeltaTau += factor * (delta * h.DeltaTau + h.Tau);
        sum.DeltaDeltaTau += factor * (delta * h.DeltaDeltaTau + 2 * h.DeltaTau);
        sum.DeltaTauTau += factor * (delta * h.DeltaTauTau + h.TauTau);
    }

    private static double BellCurveExponent(in NonAnalyticCoefficients row, double tau, double delta) =>
        row.C * (delta - 1) * (delta - 1) + row.D * (tau - 1) * (tau - 1);

    private static double MoveAwayFromOne(double value) =>
        Math.Abs(value - 1) < SmallestDistance ? 1 + SmallestDistance : value;

    /// <summary>factor·|delta - 1|^power</summary>
    private static TaylorSeries PowerOfDistanceToOne(double delta, double factor, double power)
    {
        double x = delta - 1;
        DerivativesByDelta p = DerivativesByDelta.OfPower(x, Math.Log(Math.Abs(x)), factor, power);
        return TaylorSeries.OfDelta(p.Value, p.First, p.Second, p.Third, p.Fourth);
    }

    /// <summary>delta·exp(-C·(delta - 1)²)</summary>
    private static TaylorSeries DeltaTimesBellCurve(double delta, double c)
    {
        (double value, double first, double second, double third, double fourth) = BellCurveDerivatives(delta, c);
        return TaylorSeries.OfDelta(
            delta * value,
            delta * first + value,
            delta * second + 2 * first,
            delta * third + 3 * second,
            delta * fourth + 4 * third);
    }

    /// <summary>exp(-D·(tau - 1)²)</summary>
    private static TaylorSeries BellCurve(double tau, double d)
    {
        (double value, double first, double second, double third, double fourth) = BellCurveDerivatives(tau, d);
        return TaylorSeries.OfTau(value, first, second, third, fourth);
    }

    private static (double Value, double First, double Second, double Third, double Fourth) BellCurveDerivatives(
        double variable, double strength)
    {
        double x = variable - 1;
        double value = Math.Exp(-strength * x * x);
        double slope = -2 * strength * x;
        double curvature = -2 * strength;

        double first = slope * value;
        double second = slope * first + curvature * value;
        double third = slope * second + 2 * curvature * first;
        double fourth = slope * third + 3 * curvature * second;
        return (value, first, second, third, fourth);
    }

    /// <summary>A function of delta at a fixed tau, with its first four derivatives.</summary>
    private readonly record struct DerivativesByDelta(
        double Value, double First, double Second, double Third, double Fourth)
    {
        /// <summary>factor·|x|^power, where x is delta - 1.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static DerivativesByDelta OfPower(double x, double logarithm, double factor, double power)
        {
            double perX = 1 / x;
            double value = factor * Math.Exp(power * logarithm);
            double first = value * power * perX;
            double second = first * (power - 1) * perX;
            double third = second * (power - 2) * perX;
            double fourth = third * (power - 3) * perX;
            return new DerivativesByDelta(value, first, second, third, fourth);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public DerivativesByDelta Plus(double constant) => this with { Value = Value + constant };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public DerivativesByDelta Plus(in DerivativesByDelta other) => new(
            Value + other.Value,
            First + other.First,
            Second + other.Second,
            Third + other.Third,
            Fourth + other.Fourth);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public DerivativesByDelta Square() => new(
            Value * Value,
            2 * Value * First,
            2 * (First * First + Value * Second),
            2 * (3 * First * Second + Value * Third),
            2 * (3 * Second * Second + 4 * First * Third + Value * Fourth));
    }
}
