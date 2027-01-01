using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;
using CoolPropSharp.Helmholtz.Residual;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Helmholtz;

/// <summary>
/// The terms of one or several Helmholtz energies, arranged for a fast calculation of their weighted sum.
/// </summary>
/// <remarks>
/// <para>
/// At one temperature each <see cref="Summand"/> is a number times a function of the density, and many summands have the same
/// function. Water has 54 summands with 32 functions such as delta^2·exp(-delta), a mixture of 14 gases more than 500 with
/// about 120. So the numbers of summands with the same function are added up once for a temperature. After that a search for
/// the density only has to calculate the different functions.
/// </para>
/// <para>
/// The first rows of the table belong to one summand for each function, in the order of <see cref="DensityFactors"/>. The other
/// summands follow. This way the numbers of the first rows are already in the right places, and only those of the others have
/// to be added to them.
/// </para>
/// </remarks>
internal sealed class SummandTable
{
    /// <summary>Shared by all energies that have no summand, such as those of cubic equations.</summary>
    private static readonly SummandTable s_empty = new([]);

    /// <summary>The position of the function of the density of each row.</summary>
    private readonly int[] _positions;

    /// <summary>The energy to which each row belongs. Rows that only fill up count for the first one.</summary>
    private readonly int[] _energies;

    private readonly int _energyCount;

    /// <summary>What <see cref="SeriesForFit"/> has calculated so far.</summary>
    private readonly ConcurrentDictionary<(double Lower, double Upper, int Degree), double[]> _seriesForFit = new();

    /// <summary>The same for <see cref="SlopesForFit"/>.</summary>
    private readonly ConcurrentDictionary<
        (IHelmholtzTerm Term, double Lower, double Upper, int Degree), Func<double, int, double>> _slopesForFit = new();

    /// <param name="energies">The Helmholtz energies whose weighted sum is wanted.</param>
    public SummandTable(IEnumerable<HelmholtzEnergy> energies)
    {
        var summands = new List<(Summand Summand, int Energy)>();
        var others = ImmutableArray.CreateBuilder<(IHelmholtzTerm Term, double Factor, int Energy)>();
        foreach ((int energy, HelmholtzEnergy whole) in energies.Index())
        {
            _energyCount++;
            foreach ((IHelmholtzTerm term, double factor) in SingleTermsOf(whole, 1))
            {
                if (term is SeparableTerm separable)
                {
                    summands.AddRange(separable.Summands.Select(row => (row with { N = factor * row.N }, energy)));
                }
                else
                {
                    others.Add((term, factor, energy));
                }
            }
        }

        OtherTerms = others.ToImmutable();

        // Functions with the same kind of exponential follow each other, so that few vectors have to calculate both kinds.
        var sameFunction = summands.GroupBy(row => row.Summand.OfDensity)
            .OrderBy(group => (group.Key.Eta != 0, group.Key.C != 0))
            .ToList();
        DensityFactors = new DensityFactorTable([.. sameFunction.Select(group => group.Key)]);

        var rows = sameFunction.Select(group => group.First()).ToList();
        rows.AddRange(Enumerable.Repeat((default(Summand), 0), DensityFactors.Length - rows.Count));
        var positions = Enumerable.Range(0, rows.Count).ToList();
        foreach ((int position, IGrouping<DensityFactor, (Summand Summand, int Energy)> group) in sameFunction.Index())
        {
            foreach ((Summand Summand, int Energy) repeated in group.Skip(1))
            {
                rows.Add(repeated);
                positions.Add(position);
            }
        }

        TemperatureFactors = new TemperatureFactorTable([.. rows.Select(row => row.Summand.OfTemperature)]);
        Constants = Column.Of(rows, row => row.Summand.N);
        _positions = [.. positions];
        _energies = [.. rows.Select(row => row.Energy)];
    }

    /// <summary>The constant factor n of each row. It is zero for rows that only fill up.</summary>
    public double[] Constants { get; }

    /// <summary>The terms that are no sum of products, each with its factor and the position of its energy.</summary>
    public ImmutableArray<(IHelmholtzTerm Term, double Factor, int Energy)> OtherTerms { get; }

    /// <summary>The different functions of the density.</summary>
    public DensityFactorTable DensityFactors { get; }

    /// <summary>The function of the temperature of each row.</summary>
    public TemperatureFactorTable TemperatureFactors { get; }

    /// <summary>
    /// Prepares terms that are no sum of products. There is nothing to arrange, so this takes hardly any time. That matters
    /// for a cubic equation, which is created again for every composition.
    /// </summary>
    /// <param name="terms">The terms.</param>
    /// <param name="factor">The number they are multiplied by.</param>
    public static PreparedEnergy WithoutSummands(ImmutableArray<IHelmholtzTerm> terms, double factor) =>
        new(s_empty, null, [.. terms.Select(term => (term, factor))]);

    /// <summary>Returns the sum of the energies as they are.</summary>
    public PreparedEnergy Sum() => new(this, null, [.. OtherTerms.Select(term => (term.Term, term.Factor))]);

    /// <summary>
    /// Returns the sum of the energies, each multiplied by a number. The result also gives each energy by itself, see
    /// <see cref="EnergyAtTemperature.PartsAt"/>.
    /// </summary>
    public PreparedEnergy WeightedBy(ReadOnlySpan<double> weights)
    {
        var others = ImmutableArray.CreateBuilder<(IHelmholtzTerm Term, double Factor)>(OtherTerms.Length);
        foreach ((IHelmholtzTerm term, double factor, int energy) in OtherTerms)
        {
            if (weights[energy] != 0)
            {
                others.Add((term, factor * weights[energy]));
            }
        }

        return new PreparedEnergy(this, weights.ToArray(), others.DrainToImmutable());
    }

    /// <summary>
    /// Adds up the numbers of the summands with the same function of the density. The results are in the order of
    /// <see cref="DensityFactors"/>.
    /// </summary>
    /// <param name="columns">One or several columns after each other, each with one number for each row of the table.</param>
    /// <param name="weights">
    /// The number by which each energy is multiplied. If it is null, that is 1, and the sums are written into the first rows of the
    /// columns.
    /// </param>
    /// <returns>As many columns, which are shorter if there are weights.</returns>
    public double[] AddSameFunctions(double[] columns, double[]? weights)
    {
        int rowCount = Constants.Length;
        int functionCount = DensityFactors.Length;
        int columnCount = rowCount == 0 ? 0 : columns.Length / rowCount;
        double[] sums = weights is null ? columns : new double[columnCount * functionCount];
        for (int i = 0; i < columnCount; i++)
        {
            Span<double> column = columns.AsSpan(i * rowCount, rowCount);
            if (weights is null)
            {
                AddRepeatedTo(column);
            }
            else
            {
                AddWeighted(column, weights, sums.AsSpan(i * functionCount, functionCount));
            }
        }

        return sums;
    }

    private void AddRepeatedTo(Span<double> column)
    {
        ReadOnlySpan<int> positions = _positions;
        for (int i = DensityFactors.Length; i < positions.Length; i++)
        {
            column[positions[i]] += column[i];
        }
    }

    private void AddWeighted(ReadOnlySpan<double> column, ReadOnlySpan<double> weights, Span<double> sums)
    {
        ReadOnlySpan<int> positions = _positions;
        ReadOnlySpan<int> energies = _energies;
        for (int i = 0; i < positions.Length; i++)
        {
            sums[positions[i]] += weights[energies[i]] * column[i];
        }
    }

    /// <summary>
    /// Adds up the summands of each energy by itself, without its weight. The result has the value and the derivatives up to second
    /// order, multiplied by powers of tau and delta.
    /// </summary>
    /// <param name="ofTemperature">
    /// For each row n·G(tau), after all rows its first derivative by tau, and after these the second one.
    /// </param>
    /// <param name="ofDensity">
    /// For each function of the density its value F(delta), after all functions the first derivative, and after these the second one.
    /// </param>
    public HelmholtzDerivatives[] SumsOfEnergies(ReadOnlySpan<double> ofTemperature, ReadOnlySpan<double> ofDensity)
    {
        int rowCount = Constants.Length;
        int functionCount = DensityFactors.Length;
        var sums = new HelmholtzDerivatives[_energyCount];
        for (int i = 0; i < _energies.Length; i++)
        {
            ref HelmholtzDerivatives sum = ref sums[_energies[i]];
            int position = _positions[i];
            double f = ofDensity[position];
            double fDelta = ofDensity[functionCount + position];
            double fDeltaDelta = ofDensity[2 * functionCount + position];
            double g = ofTemperature[i];
            double gTau = ofTemperature[rowCount + i];
            sum.Value += g * f;
            sum.Delta += g * fDelta;
            sum.DeltaDelta += g * fDeltaDelta;
            sum.Tau += gTau * f;
            sum.DeltaTau += gTau * fDelta;
            sum.TauTau += ofTemperature[2 * rowCount + i] * f;
        }

        return sums;
    }

    /// <summary>
    /// The Chebyshev coefficients of delta²·(dF / d delta) of all functions on an interval of delta. The first numbers are the
    /// coefficients c0 of all functions, then c1 follows and so on.
    /// </summary>
    /// <remarks>
    /// The result is remembered. A fit halves the same range again and again, so it asks for a few dozen intervals, whatever the
    /// temperature and the composition are.
    /// </remarks>
    public double[] SeriesForFit(double lower, double upper, int degree)
    {
        // The empty table belongs to all equations together, so it must not collect their intervals.
        return DensityFactors.Length == 0
            ? []
            : _seriesForFit.GetOrAdd((lower, upper, degree), static (key, table) => table.CalculateSeries(key), this);
    }

    /// <summary>
    /// The derivative by delta of a term that is no sum of products, as a function of tau and of the number of a point of the
    /// <see cref="ChebyshevTransform"/> on an interval. The result is remembered as well.
    /// </summary>
    public Func<double, int, double> SlopesForFit(IHelmholtzTerm term, double lower, double upper, int degree)
    {
        return DensityFactors.Length == 0
            ? Create((term, lower, upper, degree))
            : _slopesForFit.GetOrAdd((term, lower, upper, degree), Create);

        static Func<double, int, double> Create((IHelmholtzTerm Term, double Lower, double Upper, int Degree) key)
        {
            ChebyshevTransform transform = ChebyshevTransform.OfDegree(key.Degree);
            return key.Term.SlopesAt(
                [.. Enumerable.Range(0, key.Degree + 1).Select(i => transform.PointAt(i, key.Lower, key.Upper))]);
        }
    }

    private double[] CalculateSeries((double Lower, double Upper, int Degree) interval)
    {
        ChebyshevTransform transform = ChebyshevTransform.OfDegree(interval.Degree);
        int pointCount = interval.Degree + 1;
        int functionCount = DensityFactors.Length;
        var values = new double[functionCount, pointCount];
        for (int i = 0; i < pointCount; i++)
        {
            double delta = transform.PointAt(i, interval.Lower, interval.Upper);
            double[] slopes = delta == 0 ? new double[functionCount] : SlopesAt(delta);
            for (int function = 0; function < functionCount; function++)
            {
                values[function, i] = delta * slopes[function];
            }
        }

        var series = new double[functionCount * pointCount];
        for (int function = 0; function < functionCount; function++)
        {
            double[] coefficients = transform.CoefficientsOf(MemoryMarshal.CreateSpan(ref values[function, 0], pointCount));
            for (int k = 0; k < pointCount; k++)
            {
                series[k * functionCount + function] = coefficients[k];
            }
        }

        return series;
    }

    /// <summary>delta·(dF / d delta) of all functions.</summary>
    private double[] SlopesAt(double delta)
    {
        double logDelta = Math.Log(delta);
        var slopes = new double[DensityFactors.Length];
        for (int start = 0; start < slopes.Length; start += Vector<double>.Count)
        {
            FactorDerivatives relative = DensityFactors.At(start, delta, logDelta, out Vector<double> value);
            (value * relative.First).CopyTo(slopes, start);
        }

        return slopes;
    }

    /// <summary>
    /// An energy can contain others, for example the departure function of a pair with its factor. This takes them apart.
    /// </summary>
    private static IEnumerable<(IHelmholtzTerm Term, double Factor)> SingleTermsOf(HelmholtzEnergy energy, double factor)
    {
        double product = factor * energy.Prefactor;
        return energy.Terms.SelectMany(term => term is HelmholtzEnergy inner
            ? SingleTermsOf(inner, product)
            : [(term, product)]);
    }
}
