using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.CompilerServices;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Helmholtz;

/// <summary>A Helmholtz energy at one temperature as a function of the reduced density.</summary>
/// <remarks>
/// <para>
/// All derivatives are multiplied by powers of tau and delta as in
/// <see cref="HelmholtzDerivatives.MultipliedByPowersOf"/>.
/// </para>
/// <para>
/// The sum over all summands n·F(delta)·G(tau) is a sum over the different functions F, each multiplied by an amplitude: the
/// sum of n·G of its summands. For a derivative by tau, the amplitude is the sum of n·tau^k·(d^k G / d tau^k).
/// </para>
/// </remarks>
internal sealed class EnergyAtTemperature
{
    private readonly SummandTable _table;
    private readonly double[]? _weights;
    private readonly ImmutableArray<(IHelmholtzTerm Term, double Factor)> _otherTerms;

    /// <summary>
    /// The amplitudes for the value, then those for the first and for the second derivative by tau. One long array is created
    /// faster than three.
    /// </summary>
    private readonly double[] _amplitudes;

    /// <summary>
    /// The numbers of the single summands from which the amplitudes were added up, for <see cref="PartsAt"/>. If there are no
    /// weights, this is the same array and only the amplitudes are left in it.
    /// </summary>
    private readonly double[] _ofSummands;

    private readonly int _tauFirst;
    private readonly int _tauSecond;

    /// <param name="table">The arrangement of the summands.</param>
    /// <param name="weights">The number by which each energy in the table is multiplied, or null if that is 1.</param>
    /// <param name="otherTerms">The terms that are no sum of products, and the numbers they are multiplied by.</param>
    /// <param name="tau">Inverse reduced temperature, T_reducing / T. Must be positive.</param>
    public EnergyAtTemperature(
        SummandTable table,
        double[]? weights,
        ImmutableArray<(IHelmholtzTerm Term, double Factor)> otherTerms,
        double tau)
    {
        _table = table;
        _weights = weights;
        _otherTerms = otherTerms;
        Tau = tau;

        double[] constants = table.Constants;
        int rowCount = constants.Length;
        _ofSummands = new double[3 * rowCount];
        double logTau = Math.Log(tau);
        for (int start = 0; start < rowCount; start += Vector<double>.Count)
        {
            FactorDerivatives slopes = table.TemperatureFactors.At(start, tau, logTau, out Vector<double> ofTemperature);
            Vector<double> value = new Vector<double>(constants, start) * ofTemperature;
            value.CopyTo(_ofSummands, start);
            (value * slopes.First).CopyTo(_ofSummands, rowCount + start);
            (value * slopes.Second).CopyTo(_ofSummands, 2 * rowCount + start);
        }

        _amplitudes = table.AddSameFunctions(_ofSummands, weights);
        _tauFirst = _amplitudes.Length / 3;
        _tauSecond = 2 * _tauFirst;
    }

    /// <summary>Inverse reduced temperature.</summary>
    public double Tau { get; }

    /// <summary>
    /// Only the derivatives by delta. A search for a density needs no others.
    /// </summary>
    public DensityDerivatives AlongDensityAt(double delta)
    {
        double logDelta = Math.Log(delta);
        Vector<double> first = Vector<double>.Zero;
        Vector<double> second = Vector<double>.Zero;
        Vector<double> third = Vector<double>.Zero;
        Vector<double> fourth = Vector<double>.Zero;
        for (int start = 0; start < _table.DensityFactors.Length; start += Vector<double>.Count)
        {
            FactorDerivatives slopes = _table.DensityFactors.At(start, delta, logDelta, out Vector<double> ofDensity);
            Vector<double> product = new Vector<double>(_amplitudes, start) * ofDensity;
            first += product * slopes.First;
            second += product * slopes.Second;
            third += product * slopes.Third;
            fourth += product * slopes.Fourth;
        }

        var sum = new DensityDerivatives(Vector.Sum(first), Vector.Sum(second), Vector.Sum(third), Vector.Sum(fourth));
        return _otherTerms.IsEmpty ? sum : AddOthersTo(sum, delta);
    }

    /// <summary>Kept apart so that the compiler can optimise the usual case fully.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private DensityDerivatives AddOthersTo(DensityDerivatives sum, double delta) =>
        sum + DensityDerivatives.Of(OthersAt(delta, isComplete: false));

    /// <summary>
    /// The value and the derivatives that <see cref="HelmholtzDerivatives"/> calls the usual ones. The others are zero or have
    /// no meaning.
    /// </summary>
    public HelmholtzDerivatives UsualAt(double delta)
    {
        double logDelta = Math.Log(delta);
        Vector<double> value = Vector<double>.Zero;
        Vector<double> valueFirst = Vector<double>.Zero;
        Vector<double> valueSecond = Vector<double>.Zero;
        Vector<double> valueThird = Vector<double>.Zero;
        Vector<double> tau = Vector<double>.Zero;
        Vector<double> tauFirst = Vector<double>.Zero;
        Vector<double> tauSecond = Vector<double>.Zero;
        Vector<double> tauTau = Vector<double>.Zero;
        Vector<double> tauTauFirst = Vector<double>.Zero;
        for (int start = 0; start < _table.DensityFactors.Length; start += Vector<double>.Count)
        {
            FactorDerivatives slopes = _table.DensityFactors.At(start, delta, logDelta, out Vector<double> ofDensity);

            Vector<double> product = new Vector<double>(_amplitudes, start) * ofDensity;
            value += product;
            valueFirst += product * slopes.First;
            valueSecond += product * slopes.Second;
            valueThird += product * slopes.Third;

            product = new Vector<double>(_amplitudes, _tauFirst + start) * ofDensity;
            tau += product;
            tauFirst += product * slopes.First;
            tauSecond += product * slopes.Second;

            product = new Vector<double>(_amplitudes, _tauSecond + start) * ofDensity;
            tauTau += product;
            tauTauFirst += product * slopes.First;
        }

        HelmholtzDerivatives sum = _otherTerms.IsEmpty ? default : OthersAt(delta, isComplete: false);
        sum.Value += Vector.Sum(value);
        sum.Delta += Vector.Sum(valueFirst);
        sum.DeltaDelta += Vector.Sum(valueSecond);
        sum.DeltaDeltaDelta += Vector.Sum(valueThird);
        sum.Tau += Vector.Sum(tau);
        sum.DeltaTau += Vector.Sum(tauFirst);
        sum.DeltaDeltaTau += Vector.Sum(tauSecond);
        sum.TauTau += Vector.Sum(tauTau);
        sum.DeltaTauTau += Vector.Sum(tauTauFirst);
        return sum;
    }

    /// <summary>Only what enthalpy, entropy and the other energies need.</summary>
    public EnergyTerms EnergiesAt(double delta)
    {
        double logDelta = Math.Log(delta);
        Vector<double> value = Vector<double>.Zero;
        Vector<double> valueFirst = Vector<double>.Zero;
        Vector<double> tau = Vector<double>.Zero;
        for (int start = 0; start < _table.DensityFactors.Length; start += Vector<double>.Count)
        {
            FactorDerivatives slopes = _table.DensityFactors.At(start, delta, logDelta, out Vector<double> ofDensity);
            Vector<double> product = new Vector<double>(_amplitudes, start) * ofDensity;
            value += product;
            valueFirst += product * slopes.First;
            tau += new Vector<double>(_amplitudes, _tauFirst + start) * ofDensity;
        }

        var sum = new EnergyTerms(Vector.Sum(value), Vector.Sum(valueFirst), Vector.Sum(tau));
        return _otherTerms.IsEmpty ? sum : AddOthersTo(sum, delta);
    }

    /// <inheritdoc cref="AddOthersTo(DensityDerivatives, double)"/>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private EnergyTerms AddOthersTo(EnergyTerms sum, double delta)
    {
        HelmholtzDerivatives others = OthersAt(delta, isComplete: false);
        return new EnergyTerms(others.Value + sum.Value, others.Delta + sum.Delta, others.Tau + sum.Tau);
    }

    /// <summary>The value and all derivatives up to total order four.</summary>
    public HelmholtzDerivatives CompleteAt(double delta)
    {
        HelmholtzDerivatives sum = OthersAt(delta, isComplete: true);
        (double[] tauThird, double[] tauFourth) = HigherAmplitudes();
        double logDelta = Math.Log(delta);
        Span<DensitySums> sums = stackalloc DensitySums[5];
        sums.Clear();
        for (int start = 0; start < _table.DensityFactors.Length; start += Vector<double>.Count)
        {
            FactorDerivatives slopes = _table.DensityFactors.At(start, delta, logDelta, out Vector<double> ofDensity);
            sums[0].Add(new Vector<double>(_amplitudes, start) * ofDensity, slopes);
            sums[1].Add(new Vector<double>(_amplitudes, _tauFirst + start) * ofDensity, slopes);
            sums[2].Add(new Vector<double>(_amplitudes, _tauSecond + start) * ofDensity, slopes);
            sums[3].Add(new Vector<double>(tauThird, start) * ofDensity, slopes);
            sums[4].Add(new Vector<double>(tauFourth, start) * ofDensity, slopes);
        }

        sum.Value += Vector.Sum(sums[0].Value);
        sum.Delta += Vector.Sum(sums[0].First);
        sum.DeltaDelta += Vector.Sum(sums[0].Second);
        sum.DeltaDeltaDelta += Vector.Sum(sums[0].Third);
        sum.DeltaDeltaDeltaDelta += Vector.Sum(sums[0].Fourth);

        sum.Tau += Vector.Sum(sums[1].Value);
        sum.DeltaTau += Vector.Sum(sums[1].First);
        sum.DeltaDeltaTau += Vector.Sum(sums[1].Second);
        sum.DeltaDeltaDeltaTau += Vector.Sum(sums[1].Third);

        sum.TauTau += Vector.Sum(sums[2].Value);
        sum.DeltaTauTau += Vector.Sum(sums[2].First);
        sum.DeltaDeltaTauTau += Vector.Sum(sums[2].Second);

        sum.TauTauTau += Vector.Sum(sums[3].Value);
        sum.DeltaTauTauTau += Vector.Sum(sums[3].First);

        sum.TauTauTauTau += Vector.Sum(sums[4].Value);
        return sum;
    }

    /// <summary>
    /// The Chebyshev coefficients of delta²·(d alpha / d delta) on an interval of delta. See
    /// <see cref="SummandTable.SeriesForFit"/>.
    /// </summary>
    public double[] SeriesForFit(double lower, double upper, int degree)
    {
        double[] ofFunctions = _table.SeriesForFit(lower, upper, degree);
        int functionCount = _table.DensityFactors.Length;
        double[] coefficients = _otherTerms.IsEmpty ? new double[degree + 1] : SeriesOfOthers(lower, upper, degree);
        for (int k = 0; k <= degree; k++)
        {
            Vector<double> sum = Vector<double>.Zero;
            for (int start = 0; start < functionCount; start += Vector<double>.Count)
            {
                sum += new Vector<double>(_amplitudes, start) * new Vector<double>(ofFunctions, k * functionCount + start);
            }

            coefficients[k] += Vector.Sum(sum);
        }

        return coefficients;
    }

    private double[] SeriesOfOthers(double lower, double upper, int degree)
    {
        ChebyshevTransform transform = ChebyshevTransform.OfDegree(degree);
        Span<double> values = stackalloc double[degree + 1];
        values.Clear();
        foreach ((IHelmholtzTerm term, double factor) in _otherTerms)
        {
            Func<double, int, double> slopeAt = _table.SlopesForFit(term, lower, upper, degree);
            for (int i = 0; i < values.Length; i++)
            {
                // At zero density delta² is zero, and the terms cannot be evaluated.
                double delta = transform.PointAt(i, lower, upper);
                values[i] += delta == 0 ? 0 : factor * delta * delta * slopeAt(Tau, i);
            }
        }

        return transform.CoefficientsOf(values);
    }

    /// <summary>
    /// Each of the energies by itself, without its weight, in the order of the table: the value and the derivatives up to second
    /// order. The derivatives of a mixture by its mole fractions are made of them.
    /// </summary>
    /// <remarks>
    /// All energies share the functions of the density, so this takes hardly longer than their sum. It is only possible for a sum
    /// with weights.
    /// </remarks>
    public HelmholtzDerivatives[] PartsAt(double delta)
    {
        if (_weights is null)
        {
            throw new InvalidOperationException("The parts of an energy without weights are not kept apart.");
        }

        int count = _table.DensityFactors.Length;
        Span<double> functions = stackalloc double[3 * count];
        double logDelta = Math.Log(delta);
        for (int start = 0; start < count; start += Vector<double>.Count)
        {
            FactorDerivatives slopes = _table.DensityFactors.At(start, delta, logDelta, out Vector<double> ofDensity);
            ofDensity.CopyTo(functions[start..]);
            (ofDensity * slopes.First).CopyTo(functions[(count + start)..]);
            (ofDensity * slopes.Second).CopyTo(functions[(2 * count + start)..]);
        }

        HelmholtzDerivatives[] parts = _table.SumsOfEnergies(_ofSummands, functions);
        foreach ((IHelmholtzTerm term, double factor, int energy) in _table.OtherTerms)
        {
            var single = new HelmholtzDerivatives();
            term.AddUsualTo(ref single, Tau, delta);
            parts[energy].Add(single.MultipliedByPowersOf(Tau, delta), factor);
        }

        return parts;
    }

    /// <summary>The amplitudes for the third and the fourth derivative by tau, which are seldom needed.</summary>
    private (double[] Third, double[] Fourth) HigherAmplitudes()
    {
        double[] constants = _table.Constants;
        var third = new double[constants.Length];
        var fourth = new double[constants.Length];
        double logTau = Math.Log(Tau);
        for (int start = 0; start < constants.Length; start += Vector<double>.Count)
        {
            FactorDerivatives slopes = _table.TemperatureFactors.At(start, Tau, logTau, out Vector<double> ofTemperature);
            Vector<double> value = new Vector<double>(constants, start) * ofTemperature;
            (value * slopes.Third).CopyTo(third, start);
            (value * slopes.Fourth).CopyTo(fourth, start);
        }

        return (_table.AddSameFunctions(third, _weights), _table.AddSameFunctions(fourth, _weights));
    }

    private HelmholtzDerivatives OthersAt(double delta, bool isComplete)
    {
        var sum = new HelmholtzDerivatives();
        foreach ((IHelmholtzTerm term, double factor) in _otherTerms)
        {
            var single = new HelmholtzDerivatives();
            if (isComplete)
            {
                term.AddTo(ref single, Tau, delta);
            }
            else
            {
                term.AddUsualTo(ref single, Tau, delta);
            }

            sum.Add(single.MultipliedByPowersOf(Tau, delta), factor);
        }

        return sum;
    }

    /// <summary>Running totals of amplitudes times functions of the density and their derivatives by delta.</summary>
    private struct DensitySums
    {
        public Vector<double> Value;
        public Vector<double> First;
        public Vector<double> Second;
        public Vector<double> Third;
        public Vector<double> Fourth;

        public void Add(Vector<double> product, FactorDerivatives slopes)
        {
            Value += product;
            First += product * slopes.First;
            Second += product * slopes.Second;
            Third += product * slopes.Third;
            Fourth += product * slopes.Fourth;
        }
    }
}
