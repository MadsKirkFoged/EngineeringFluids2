using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures;

/// <summary>
/// The residual Helmholtz energy F = n·alphar of a mixture and its derivatives by amounts at constant temperature and
/// volume, for a total amount of 1 mol. Everything about the components follows from this function.
/// </summary>
/// <remarks>
/// <para>
/// The method is that of M. L. Michelsen and J. M. Mollerup, Thermodynamic Models (2007), chapter 2. The derivatives are
/// plain chain rules over the variables tau, delta and x_k of alphar. They are the same for every equation of state.
/// </para>
/// <para>
/// The derivatives of the mole fractions by amounts are known: that of x_k by n_i is d_ki - x_k, with d_ki = 1 for k = i and 0
/// otherwise. So a sum over all fractions, sum_k a_k·(d_ki - x_k), is only a_i minus the average of a. In the same way the second
/// derivatives give 2·average - a_i - a_j, and the third ones 2·(a_i + a_j + a_k) - 6·average.
/// </para>
/// </remarks>
internal sealed class ResidualByAmounts
{
    private readonly MixtureResidual _alpha;
    private readonly HelmholtzDerivatives _total;
    private readonly Composition _x;

    /// <summary>The derivatives of tau and delta by amounts.</summary>
    private readonly AmountDerivatives _tau;
    private readonly AmountDerivatives _delta;

    /// <summary>The average of the derivatives of alphar by mole fractions.</summary>
    private readonly double _averageSlope;

    /// <summary>The derivatives of alphar by n_i, of its derivative by tau, and of its derivative by delta.</summary>
    private readonly double[] _alphaByAmount;
    private readonly double[] _tauByAmount;
    private readonly double[] _deltaByAmount;

    /// <summary>
    /// The derivative of alphar by x_k and by n_i at [k, i], and its average over k at [i]. Empty if the second order was not
    /// requested.
    /// </summary>
    private readonly double[,] _fractionByAmount = new double[0, 0];
    private readonly double[] _averageByAmount = [];

    /// <param name="mixture">The equation for the composition.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="order">The highest order of the derivatives by amounts, at least the first.</param>
    /// <param name="known">The same with a lower order, or null. Its equation is not evaluated again if that is not necessary.</param>
    public ResidualByAmounts(
        IMixtureAtComposition mixture,
        double temperature,
        double density,
        CompositionOrder order,
        ResidualByAmounts? known = null)
    {
        ReducingState reducing = mixture.ReducingStateWith(order);
        TauValue = reducing.Temperature.Value / temperature;
        DeltaValue = density * reducing.Volume.Value;
        _x = mixture.Composition;
        _alpha = known is { _alpha.HasSecond: true } && order == CompositionOrder.Second
            ? known._alpha
            : mixture.ResidualAt(TauValue, DeltaValue, order);
        _total = _alpha.Total;
        _tau = AmountDerivatives.OfTau(TauValue, reducing.Temperature, _x.AsSpan(), order);
        _delta = AmountDerivatives.OfDelta(DeltaValue, reducing.Volume, _x.AsSpan(), order);

        int count = _x.Count;
        var average = new HelmholtzDerivatives();
        for (int k = 0; k < count; k++)
        {
            average.Add(_alpha.First[k], _x[k]);
        }

        _averageSlope = average.Value;
        _alphaByAmount = new double[count];
        _tauByAmount = new double[count];
        _deltaByAmount = new double[count];
        for (int i = 0; i < count; i++)
        {
            ref readonly HelmholtzDerivatives first = ref _alpha.First[i];
            _alphaByAmount[i] = OverTauAndDelta(Alpha.Tau, Alpha.Delta, i) + first.Value - average.Value;
            _tauByAmount[i] = OverTauAndDelta(Alpha.TauTau, Alpha.DeltaTau, i) + first.Tau - average.Tau;
            _deltaByAmount[i] = OverTauAndDelta(Alpha.DeltaTau, Alpha.DeltaDelta, i) + first.Delta - average.Delta;
        }

        if (order >= CompositionOrder.Second)
        {
            (_fractionByAmount, _averageByAmount) = FractionsByAmounts();
        }
    }

    /// <summary>tau of the state.</summary>
    public double TauValue { get; }

    /// <summary>delta of the state.</summary>
    public double DeltaValue { get; }

    /// <summary>alphar with its derivatives by tau and delta. Those that <see cref="MixtureResidual"/> names are missing.</summary>
    public ref readonly HelmholtzDerivatives Alpha => ref _total;

    /// <summary>dF/dn_i, the residual chemical potential of a component divided by R·T.</summary>
    public double First(int i) => Alpha.Value + _alphaByAmount[i];

    /// <summary>tau times the derivative of <see cref="First"/> by tau, at constant delta and composition.</summary>
    /// <remarks>The derivative of tau by n_i is itself proportional to tau, which gives the last term.</remarks>
    public double FirstByTau(int i) => TauValue * (Alpha.Tau + _tauByAmount[i]) + Alpha.Tau * _tau.First[i];

    /// <summary>delta times the derivative of <see cref="First"/> by delta, at constant tau and composition.</summary>
    public double FirstByDelta(int i) =>
        DeltaValue * (Alpha.Delta + _deltaByAmount[i]) + Alpha.Delta * _delta.First[i];

    /// <summary>d²F/(dn_i·dn_j). It needs the second order.</summary>
    public double Second(int i, int j) => _alphaByAmount[i] + _alphaByAmount[j] + AlphaByAmounts(i, j);

    /// <summary>d³F/(dn_i·dn_j·dn_k) for all components. It needs the third order.</summary>
    public double[,,] Third()
    {
        int count = _x.Count;
        var result = new double[count, count, count];
        for (int k = 0; k < count; k++)
        {
            double[,] atConstantSlopes = new CurvatureByAmount(this, k).OverTwoAmounts();
            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < count; j++)
                {
                    result[i, j, k] = AlphaByAmounts(i, j) + AlphaByAmounts(i, k) + AlphaByAmounts(j, k)
                        + atConstantSlopes[i, j] + WithSecondDerivatives(i, j, k) + WithSecondDerivatives(j, i, k)
                        + WithSecondDerivatives(k, i, j) + WithThirdDerivatives(i, j, k);
                }
            }
        }

        return result;
    }

    /// <summary>The second derivative of alphar by n_i and n_j.</summary>
    private double AlphaByAmounts(int i, int j) =>
        OverTauAndDelta(_tauByAmount[j], _deltaByAmount[j], i) + _fractionByAmount[i, j] - _averageByAmount[j]
        + Alpha.Tau * _tau.Second[i, j] + Alpha.Delta * _delta.Second[i, j]
        + 2 * _averageSlope - _alpha.First[i].Value - _alpha.First[j].Value;

    /// <summary>The part of the chain rule for n_i that belongs to tau and delta.</summary>
    /// <param name="slopeByTau">The derivative of a function by tau.</param>
    /// <param name="slopeByDelta">Its derivative by delta.</param>
    /// <param name="i">Index of the component.</param>
    private double OverTauAndDelta(double slopeByTau, double slopeByDelta, int i) =>
        slopeByTau * _tau.First[i] + slopeByDelta * _delta.First[i];

    /// <summary>Calculates <see cref="_fractionByAmount"/> and its average.</summary>
    private (double[,] Values, double[] Averages) FractionsByAmounts()
    {
        int count = _x.Count;
        var values = new double[count, count];
        var averages = new double[count];
        for (int k = 0; k < count; k++)
        {
            double average = 0;
            for (int l = 0; l < count; l++)
            {
                average += _x[l] * _alpha.Second[k, l].Value;
            }

            for (int i = 0; i < count; i++)
            {
                values[k, i] = OverTauAndDelta(_alpha.First[k].Tau, _alpha.First[k].Delta, i)
                    + _alpha.Second[k, i].Value - average;
                averages[i] += _x[k] * values[k, i];
            }
        }

        return (values, averages);
    }

    /// <summary>
    /// In the third derivative: the slopes of alphar after n_i, times the second derivatives of the variables by the others.
    /// </summary>
    private double WithSecondDerivatives(int i, int j, int k) =>
        _tauByAmount[i] * _tau.Second[j, k] + _deltaByAmount[i] * _delta.Second[j, k]
        + 2 * _averageByAmount[i] - _fractionByAmount[j, i] - _fractionByAmount[k, i];

    /// <summary>In the third derivative: the slopes of alphar, times the third derivatives of the variables.</summary>
    private double WithThirdDerivatives(int i, int j, int k) =>
        Alpha.Tau * _tau.Third[i, j, k] + Alpha.Delta * _delta.Third[i, j, k]
        + 2 * (_alpha.First[i].Value + _alpha.First[j].Value + _alpha.First[k].Value) - 6 * _averageSlope;

    /// <summary>
    /// The second derivatives of alphar by its variables, and how each of them changes with n_k. This is the part of the third
    /// derivative of alphar by amounts that contains only first derivatives of the variables.
    /// </summary>
    private readonly struct CurvatureByAmount(ResidualByAmounts residual, int k)
    {
        /// <summary>Applies the chain rule for n_i and n_j to the matrix of the changes.</summary>
        public double[,] OverTwoAmounts()
        {
            int count = residual._x.Count;
            HelmholtzDerivatives total = OverAmount(residual.Alpha, residual._alpha.First);
            var byFraction = new HelmholtzDerivatives[count];
            var ofFractions = new double[count, count];
            for (int l = 0; l < count; l++)
            {
                byFraction[l] = OverAmount(residual._alpha.First[l], RowOf(residual._alpha.Second, l));
                for (int m = 0; m < count; m++)
                {
                    ofFractions[l, m] = OverAmount(residual._alpha.Second[l, m], RowOf(residual._alpha.Third, l, m)).Value;
                }
            }

            return residual.OverTwoAmounts(total, byFraction, ofFractions);
        }

        /// <summary>The derivative by n_k of a function, with those derivatives by tau and delta that are needed.</summary>
        private HelmholtzDerivatives OverAmount(in HelmholtzDerivatives f, ReadOnlySpan<HelmholtzDerivatives> byFraction)
        {
            var sum = new HelmholtzDerivatives
            {
                Value = residual.OverTauAndDelta(f.Tau, f.Delta, k),
                Tau = residual.OverTauAndDelta(f.TauTau, f.DeltaTau, k),
                Delta = residual.OverTauAndDelta(f.DeltaTau, f.DeltaDelta, k),
                TauTau = residual.OverTauAndDelta(f.TauTauTau, f.DeltaTauTau, k),
                DeltaTau = residual.OverTauAndDelta(f.DeltaTauTau, f.DeltaDeltaTau, k),
                DeltaDelta = residual.OverTauAndDelta(f.DeltaDeltaTau, f.DeltaDeltaDelta, k),
            };
            for (int l = 0; l < byFraction.Length; l++)
            {
                sum.Add(byFraction[l], (l == k ? 1 : 0) - residual._x[l]);
            }

            return sum;
        }

        private static HelmholtzDerivatives[] RowOf(HelmholtzDerivatives[,] matrix, int l)
        {
            var row = new HelmholtzDerivatives[matrix.GetLength(1)];
            for (int m = 0; m < row.Length; m++)
            {
                row[m] = matrix[l, m];
            }

            return row;
        }

        private static HelmholtzDerivatives[] RowOf(HelmholtzDerivatives[,,]? cube, int l, int m)
        {
            var row = new HelmholtzDerivatives[cube?.GetLength(2) ?? 0];
            for (int n = 0; n < row.Length; n++)
            {
                row[n] = cube![l, m, n];
            }

            return row;
        }
    }

    /// <summary>Applies the chain rule for n_i and n_j to a symmetric matrix over the variables tau, delta and x_l.</summary>
    /// <param name="total">The entries for tau and delta twice, as derivatives of a function.</param>
    /// <param name="byFraction">The entries for x_l with tau or delta.</param>
    /// <param name="ofFractions">The entries for x_l and x_m.</param>
    private double[,] OverTwoAmounts(
        in HelmholtzDerivatives total, HelmholtzDerivatives[] byFraction, double[,] ofFractions)
    {
        int count = _x.Count;
        var average = new HelmholtzDerivatives();
        var averageOfRow = new double[count];
        double averageOfAll = 0;
        for (int l = 0; l < count; l++)
        {
            average.Add(byFraction[l], _x[l]);
            for (int m = 0; m < count; m++)
            {
                averageOfRow[l] += _x[m] * ofFractions[l, m];
            }

            averageOfAll += _x[l] * averageOfRow[l];
        }

        var result = new double[count, count];
        for (int i = 0; i < count; i++)
        {
            double tau = OverTauAndDelta(total.TauTau, total.DeltaTau, i) + byFraction[i].Tau - average.Tau;
            double delta = OverTauAndDelta(total.DeltaTau, total.DeltaDelta, i) + byFraction[i].Delta - average.Delta;
            for (int j = 0; j < count; j++)
            {
                result[i, j] = OverTauAndDelta(tau, delta, j)
                    + OverTauAndDelta(byFraction[j].Tau - average.Tau, byFraction[j].Delta - average.Delta, i)
                    + ofFractions[i, j] - averageOfRow[i] - averageOfRow[j] + averageOfAll;
            }
        }

        return result;
    }
}
