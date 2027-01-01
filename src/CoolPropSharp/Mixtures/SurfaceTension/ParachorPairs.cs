using System.Collections.Frozen;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Mixtures.SurfaceTension;

/// <summary>The fitted numbers of the parachor model, from <c>data/mixtures/surface-tension-pairs.json</c>.</summary>
internal sealed class ParachorPairs
{
    private static readonly Lazy<ParachorPairs> s_published = new(() => new ParachorPairs());

    private readonly FrozenDictionary<(string, string), double> _deltas;

    private ParachorPairs()
    {
        const string File = "surface-tension-pairs.json";
        DataNode root = DataNode.ParseAll(DataArchive.ReadText($"mixtures/{File}"), File).Single();
        Exponent = root.Number("exponent");
        _deltas = root.Children("pairs").ToFrozenDictionary(
            pair => KeyOf(pair.Texts("cas_numbers")[0], pair.Texts("cas_numbers")[1]),
            pair => pair.Number("delta"));
    }

    public static ParachorPairs Published => s_published.Value;

    /// <summary>The surface tension is proportional to this power of the density.</summary>
    public double Exponent { get; }

    /// <summary>The CAS numbers of all pairs with a fitted parameter.</summary>
    public IEnumerable<(string First, string Second)> All => _deltas.Keys;

    /// <summary>
    /// delta, by which the parachor of two different molecules is smaller than the average of both. It is 0 for a pair that was
    /// not fitted: the model is predictive then.
    /// </summary>
    /// <param name="first">CAS number of a fluid.</param>
    /// <param name="second">CAS number of the other one. The order does not matter.</param>
    public double DeltaOf(string first, string second) => _deltas.GetValueOrDefault(KeyOf(first, second));

    private static (string, string) KeyOf(string first, string second) =>
        string.CompareOrdinal(first, second) <= 0 ? (first, second) : (second, first);
}
