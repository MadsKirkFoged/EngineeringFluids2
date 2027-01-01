using System.Numerics;
using System.Runtime.CompilerServices;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Helmholtz;

/// <summary>
/// A list of <see cref="DensityFactor"/> in columns, so that several of them can be calculated at once.
/// </summary>
internal sealed class DensityFactorTable(IReadOnlyList<DensityFactor> factors)
{
    private readonly double[] _d = Column.Of(factors, factor => factor.D);
    private readonly double[] _c = Column.Of(factors, factor => factor.C);
    private readonly double[] _l = Column.Of(factors, factor => factor.L);
    private readonly double[] _eta = Column.Of(factors, factor => factor.Eta);
    private readonly double[] _epsilon = Column.Of(factors, factor => factor.Epsilon);
    private readonly double[] _beta = Column.Of(factors, factor => factor.Beta);
    private readonly double[] _gamma = Column.Of(factors, factor => factor.Gamma);

    // Which vectors have a factor with such an exponential. The others need not calculate it.
    private readonly bool[] _hasPowerDecay = Column.VectorsWith(factors, factor => factor.C != 0);
    private readonly bool[] _hasBell = Column.VectorsWith(factors, factor => factor.Eta != 0);
    private readonly bool[] _hasLinearDecay = Column.VectorsWith(factors, factor => factor.Beta != 0);

    /// <summary>The number of factors, rounded up to a multiple of the size of a vector.</summary>
    public int Length => _d.Length;

    /// <summary>Calculates the factors that fill one vector.</summary>
    /// <param name="start">Position of the first of them.</param>
    /// <param name="delta">Reduced density.</param>
    /// <param name="logDelta">Its logarithm.</param>
    /// <param name="value">The factors.</param>
    /// <returns>Their derivatives, divided by the factors.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FactorDerivatives At(int start, double delta, double logDelta, out Vector<double> value)
    {
        int vector = start / Vector<double>.Count;
        var d = new Vector<double>(_d, start);
        Vector<double> exponent = d * logDelta;
        FactorDerivatives slopes = default;
        if (_hasPowerDecay[vector])
        {
            var l = new Vector<double>(_l, start);
            Vector<double> decay = -new Vector<double>(_c, start) * Vector.Exp(l * logDelta);
            exponent += decay;
            slopes = FactorDerivatives.OfPower(decay, l);
        }

        if (_hasBell[vector])
        {
            var eta = new Vector<double>(_eta, start);
            var epsilon = new Vector<double>(_epsilon, start);
            Vector<double> distance = Vector.Create(delta) - epsilon;
            exponent -= eta * distance * distance;
            slopes += FactorDerivatives.OfBellExponent(delta, eta, epsilon);
        }

        if (_hasLinearDecay[vector])
        {
            slopes += LinearDecayAt(start, delta, out Vector<double> decay);
            exponent += decay;
        }

        value = Vector.Exp(exponent);
        return slopes.OfExponentialTimesPower(d);
    }

    /// <summary>
    /// u = -beta·(delta - gamma) and its derivatives. Only the mixture models of GERG have it. It is kept apart so that the
    /// compiler can optimise the usual exponentials fully.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private FactorDerivatives LinearDecayAt(int start, double delta, out Vector<double> value)
    {
        var beta = new Vector<double>(_beta, start);
        value = -beta * (Vector.Create(delta) - new Vector<double>(_gamma, start));
        return new FactorDerivatives(-beta * delta, Vector<double>.Zero, Vector<double>.Zero, Vector<double>.Zero);
    }
}

/// <summary>
/// A list of <see cref="TemperatureFactor"/> in columns, so that several of them can be calculated at once.
/// </summary>
internal sealed class TemperatureFactorTable(IReadOnlyList<TemperatureFactor> factors)
{
    private readonly double[] _t = Column.Of(factors, factor => factor.T);
    private readonly double[] _omega = Column.Of(factors, factor => factor.Omega);
    private readonly double[] _m = Column.Of(factors, factor => factor.M);
    private readonly double[] _beta = Column.Of(factors, factor => factor.Beta);
    private readonly double[] _gamma = Column.Of(factors, factor => factor.Gamma);
    private readonly double[] _lowest = ParabolaColumn(factors, parabola => parabola.Lowest);
    private readonly double[] _strength = ParabolaColumn(factors, parabola => parabola.Strength);
    private readonly double[] _centre = ParabolaColumn(factors, parabola => parabola.Centre);

    // Which vectors have a factor with such an exponential. The others need not calculate it.
    private readonly bool[] _hasBell = Column.VectorsWith(factors, factor => factor.Beta != 0);
    private readonly bool[] _hasRareExponential =
        Column.VectorsWith(factors, factor => factor.Omega != 0 || factor.Parabola is not null);

    /// <summary>The number of factors, rounded up to a multiple of the size of a vector.</summary>
    public int Length => _t.Length;

    /// <summary>Calculates the factors that fill one vector.</summary>
    /// <param name="start">Position of the first of them.</param>
    /// <param name="tau">Inverse reduced temperature.</param>
    /// <param name="logTau">Its logarithm.</param>
    /// <param name="value">The factors.</param>
    /// <returns>Their derivatives, divided by the factors.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FactorDerivatives At(int start, double tau, double logTau, out Vector<double> value)
    {
        int vector = start / Vector<double>.Count;
        var t = new Vector<double>(_t, start);
        Vector<double> exponent = t * logTau;
        FactorDerivatives slopes = default;
        if (_hasBell[vector])
        {
            var beta = new Vector<double>(_beta, start);
            var gamma = new Vector<double>(_gamma, start);
            Vector<double> distance = Vector.Create(tau) - gamma;
            exponent -= beta * distance * distance;
            slopes += FactorDerivatives.OfBellExponent(tau, beta, gamma);
        }

        if (_hasRareExponential[vector])
        {
            slopes += RareExponentsAt(start, tau, logTau, out Vector<double> rare);
            exponent += rare;
        }

        value = Vector.Exp(exponent);
        return slopes.OfExponentialTimesPower(t);
    }

    /// <summary>
    /// The sum of the exponents that few equations have, and its derivatives: u = -omega·tau^m + 1 / (b + a·(tau - g)²). It is
    /// kept apart so that the compiler can optimise the usual exponentials fully.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private FactorDerivatives RareExponentsAt(int start, double tau, double logTau, out Vector<double> value)
    {
        var m = new Vector<double>(_m, start);
        Vector<double> decay = -new Vector<double>(_omega, start) * Vector.Exp(m * logTau);

        var strength = new Vector<double>(_strength, start);
        var centre = new Vector<double>(_centre, start);
        Vector<double> distance = Vector.Create(tau) - centre;
        Vector<double> reciprocal =
            Vector<double>.One / (new Vector<double>(_lowest, start) + strength * distance * distance);

        value = decay + reciprocal;
        return FactorDerivatives.OfPower(decay, m)
            + FactorDerivatives.OfReciprocalParabola(tau, reciprocal, strength, centre);
    }

    private static double[] ParabolaColumn(
        IReadOnlyList<TemperatureFactor> factors, Func<Parabola, double> value) =>
        Column.Of(factors, factor => value(factor.Parabola ?? Parabola.Infinite), value(Parabola.Infinite));
}
