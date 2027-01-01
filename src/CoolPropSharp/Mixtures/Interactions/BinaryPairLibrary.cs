using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Mixtures.Interactions;

/// <summary>The fitted parameters of pairs of fluids. The pairs are found by CAS numbers.</summary>
/// <remarks>A library never changes. Adding pairs creates a new one.</remarks>
internal sealed class BinaryPairLibrary
{
    private static readonly Lazy<BinaryPairLibrary> s_shipped = new(ReadShipped);

    private readonly ImmutableDictionary<(string, string), BinaryPair> _pairs;

    private BinaryPairLibrary(ImmutableDictionary<(string, string), BinaryPair> pairs) => _pairs = pairs;

    /// <summary>The pairs that come with the library.</summary>
    public static BinaryPairLibrary Shipped => s_shipped.Value;

    /// <summary>All pairs, in no particular order.</summary>
    public IEnumerable<BinaryPair> Pairs => _pairs.Values;

    /// <summary>Returns the parameters of two fluids in this order, or null when there are none.</summary>
    public BinaryInteraction? Find(FluidData first, FluidData second) =>
        _pairs.GetValueOrDefault(KeyOf(first.Identity.CasNumber, second.Identity.CasNumber))
            ?.InteractionOf(first, second);

    /// <summary>Creates a library that also contains the pairs described by a JSON text.</summary>
    /// <param name="json">In the format of <c>data/mixtures/mixture_binary_pairs.json</c>.</param>
    /// <param name="replaceExisting">
    /// What to do with a pair that exists already: replace it when true, otherwise report an error.
    /// </param>
    /// <exception cref="InvalidFluidDataException">
    /// The text cannot be read, or a pair exists already. Nothing is added in this case.
    /// </exception>
    public BinaryPairLibrary With(string json, bool replaceExisting = false)
    {
        ImmutableDictionary<(string, string), BinaryPair> pairs = _pairs;
        foreach (BinaryPair pair in Read(json, "binary pairs"))
        {
            (string, string) key = KeyOf(pair.FirstCasNumber, pair.SecondCasNumber);
            if (pairs.ContainsKey(key) && !replaceExisting)
            {
                throw new InvalidFluidDataException(
                    $"There are parameters for {pair.Description} already. Allow existing pairs to be replaced if this is "
                    + $"intended.");
            }

            pairs = pairs.SetItem(key, pair);
        }

        return new BinaryPairLibrary(pairs);
    }

    /// <summary>
    /// A few pairs appear twice in the file of CoolProp, with an older and a newer set of parameters. The last one counts.
    /// Pairs that CoolProp does not have are in a file of their own.
    /// </summary>
    private static BinaryPairLibrary ReadShipped()
    {
        const string File = "mixture_binary_pairs.json";
        var pairs = ImmutableDictionary.CreateBuilder<(string, string), BinaryPair>();
        foreach (BinaryPair pair in Read(DataArchive.ReadText($"mixtures/{File}"), File))
        {
            pairs[KeyOf(pair.FirstCasNumber, pair.SecondCasNumber)] = pair;
        }

        return new BinaryPairLibrary(pairs.ToImmutable())
            .With(DataArchive.ReadText("mixtures/added_binary_pairs.json"));
    }

    private static IEnumerable<BinaryPair> Read(string json, string source) =>
        DataNode.ParseAll(json, source).Select(BinaryPair.Read);

    /// <summary>The same key for both orders of the two fluids.</summary>
    private static (string, string) KeyOf(string first, string second) =>
        string.CompareOrdinal(first, second) <= 0 ? (first, second) : (second, first);
}
