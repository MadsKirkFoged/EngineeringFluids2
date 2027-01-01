using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.PcSaft.Contributions;

/// <summary>
/// A power series in the packing fraction whose coefficients depend on the number of segments m. Its constants are the
/// same for all substances. They are in <c>data/pcsaft/universal-constants.json</c>.
/// </summary>
internal sealed class UniversalSeries
{
    private const string File = "pcsaft/universal-constants.json";

    private static readonly Lazy<DataNode> s_file =
        new(() => DataNode.ParseAll(DataArchive.ReadText(File), File).Single());

    private readonly ImmutableArray<ImmutableArray<double>> _rows;

    private UniversalSeries(ImmutableArray<ImmutableArray<double>> rows) => _rows = rows;

    /// <param name="group">"dispersion" or "dipole".</param>
    /// <param name="name">Name of the table in this group.</param>
    public static UniversalSeries Read(string group, string name)
    {
        DataNode node = s_file.Value.Child(group);
        ImmutableArray<ImmutableArray<double>> rows = node.Table(name);
        return rows.All(row => row.Length == 3)
            ? new UniversalSeries(rows)
            : throw node.Error($"\"{name}\" must have three numbers in every row");
    }

    /// <summary>The number of coefficients.</summary>
    public int Count => _rows.Length;

    /// <summary>
    /// Returns the coefficients c_n = c_0n + (m-1)/m c_1n + (m-1)/m (m-2)/m c_2n of the powers eta^n. This is equation 17 of
    /// Gross and Sadowski (2001).
    /// </summary>
    /// <param name="segmentNumber">m, which can be an average.</param>
    public Differentiable[] CoefficientsFor(Differentiable segmentNumber)
    {
        Differentiable first = 1 - 1 / segmentNumber;
        Differentiable second = first * (1 - 2 / segmentNumber);
        var coefficients = new Differentiable[_rows.Length];
        for (int n = 0; n < coefficients.Length; n++)
        {
            coefficients[n] = _rows[n][0] + _rows[n][1] * first + _rows[n][2] * second;
        }

        return coefficients;
    }
}
