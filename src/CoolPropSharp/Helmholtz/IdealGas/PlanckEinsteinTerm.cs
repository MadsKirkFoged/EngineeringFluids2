using System.Collections.Immutable;
using System.Numerics;
using CoolPropSharp.Data;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Helmholtz.IdealGas;

/// <summary>
/// alpha = sum of n·ln(c + d·exp(theta·tau)).
/// </summary>
/// <remarks>
/// With c = 1, d = -1 and a negative theta this is the contribution of molecular vibrations, after Planck and
/// Einstein. Other values of c and d cover the hyperbolic functions of Aly and Lee and a few special fits.
/// </remarks>
internal sealed class PlanckEinsteinTerm(ImmutableArray<PlanckEinsteinCoefficients> rows) : IHelmholtzTerm
{
    // The rows in columns, so that the processor can calculate several at once. The logarithm of a row that only fills up is zero.
    private readonly double[] _n = Column.Of(rows, row => row.N);
    private readonly double[] _theta = Column.Of(rows, row => row.Theta);
    private readonly double[] _c = Column.Of(rows, row => row.C, filling: 1);
    private readonly double[] _d = Column.Of(rows, row => row.D);

    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        for (int start = 0; start < _n.Length; start += Vector<double>.Count)
        {
            var n = new Vector<double>(_n, start);
            var c = new Vector<double>(_c, start);
            var theta = new Vector<double>(_theta, start);
            Vector<double> exponential = new Vector<double>(_d, start) * Vector.Exp(theta * tau);
            Vector<double> argument = c + exponential;

            // The share of the exponential in the argument. Its own derivative is theta·share·(c/argument).
            Vector<double> share = exponential / argument;
            Vector<double> rest = c / argument;

            Vector<double> first = n * theta * share;
            Vector<double> second = first * theta * rest;
            Vector<double> third = second * theta * (rest - share);
            Vector<double> fourth = second * theta * theta * (rest * rest - 4 * rest * share + share * share);

            sum.Value += Vector.Sum(n * Vector.Log(argument));
            sum.Tau += Vector.Sum(first);
            sum.TauTau += Vector.Sum(second);
            sum.TauTauTau += Vector.Sum(third);
            sum.TauTauTauTau += Vector.Sum(fourth);
        }
    }
}
