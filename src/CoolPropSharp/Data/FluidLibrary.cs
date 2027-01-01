using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Data;

/// <summary>
/// The pure and pseudo-pure fluids that can be found by name, alias or CAS number.
/// </summary>
/// <remarks>
/// A fluid file is read when the fluid is asked for the first time, and only once. A library never changes: adding
/// fluids creates a new library, which shares everything already read with the old one. It can be used from several
/// threads at the same time.
/// </remarks>
internal sealed class FluidLibrary
{
    private static readonly Lazy<FluidLibrary> s_shipped = new(() => new FluidLibrary(
        [.. FluidIndex.Read().Select(Entry.FromArchive)]));

    private readonly ImmutableArray<Entry> _entries;
    private readonly Dictionary<string, Entry> _entriesByKey = new(StringComparer.Ordinal);

    private FluidLibrary(ImmutableArray<Entry> entries)
    {
        _entries = entries;
        foreach (Entry entry in entries)
        {
            foreach (string key in entry.Keys)
            {
                _entriesByKey.Add(key, entry);
            }
        }
    }

    /// <summary>The fluids that come with the library.</summary>
    public static FluidLibrary Shipped => s_shipped.Value;

    /// <summary>Canonical names of all fluids, in alphabetical order; fluids added later follow at the end.</summary>
    public IEnumerable<string> Names => _entries.Select(entry => entry.Name);

    /// <summary>Tells whether a fluid with this name, alias or CAS number exists.</summary>
    public bool Contains(string nameOrCasNumber) => _entriesByKey.ContainsKey(nameOrCasNumber);

    /// <summary>
    /// Finds a fluid by name, alias or CAS number. Upper and lower case matter, but a name or alias
    /// written entirely in capitals is always accepted.
    /// </summary>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    public FluidData Find(string nameOrCasNumber) => FindEntry(nameOrCasNumber).Data;

    /// <summary>Returns the original text of a fluid's data file.</summary>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    public string FindJson(string nameOrCasNumber) => FindEntry(nameOrCasNumber).ReadJson();

    /// <summary>Creates a library that also contains the fluids described by a JSON text.</summary>
    /// <param name="json">One fluid, or a list of fluids, in the format of the files in <c>data/fluids</c>.</param>
    /// <param name="replaceExisting">
    /// What to do with a fluid that shares a name or CAS number with an existing one: replace the existing one when
    /// true, otherwise report an error.
    /// </param>
    /// <exception cref="InvalidFluidDataException">
    /// The text cannot be read, or a fluid exists already. No fluid is added in this case.
    /// </exception>
    public FluidLibrary With(string json, bool replaceExisting = false)
    {
        ImmutableArray<Entry> entries = _entries;
        foreach (DataNode file in DataNode.ParseAll(json, "fluid data"))
        {
            entries = Add(entries, Entry.FromUser(file), replaceExisting);
        }

        return new FluidLibrary(entries);
    }

    /// <summary>Creates a library in which one fluid has other data, for example another reference state.</summary>
    /// <param name="fluid">The new data. The name must be that of an existing fluid.</param>
    /// <exception cref="UnknownFluidException">There is no fluid with this name.</exception>
    public FluidLibrary With(FluidData fluid)
    {
        Entry existing = FindEntry(fluid.Identity.Name);
        return new FluidLibrary(_entries.Replace(existing, existing with { LazyData = new Lazy<FluidData>(fluid) }));
    }

    private static ImmutableArray<Entry> Add(ImmutableArray<Entry> entries, Entry added, bool replaceExisting)
    {
        Entry[] sharing = [.. entries.Where(entry => entry.Keys.Intersect(added.Keys).Any())];
        if (sharing.Length == 0)
        {
            return entries.Add(added);
        }

        if (sharing.Length > 1)
        {
            throw new InvalidFluidDataException(
                $"The fluid '{added.Name}' cannot be added, because it shares names or its CAS number with several fluids: "
                + $"{string.Join(", ", sharing.Select(entry => $"'{entry.Name}'"))}. It can replace only one of them.");
        }

        Entry existing = sharing[0];
        return replaceExisting
            ? entries.Replace(existing, added with { Keys = [.. added.Keys.Union(existing.Keys)] })
            : throw new InvalidFluidDataException(
                $"The fluid '{added.Name}' cannot be added, because it shares a name or CAS number with "
                + $"'{existing.Name}'. Allow existing fluids to be replaced if this is intended.");
    }

    private Entry FindEntry(string key)
    {
        if (_entriesByKey.TryGetValue(key, out Entry? entry))
        {
            return entry;
        }

        IReadOnlyList<string> similar = NameSuggestions.FindSimilar(key, _entriesByKey.Keys);
        string hint = similar.Count > 0
            ? $" Did you mean {string.Join(" or ", similar.Select(name => $"'{name}'"))}?"
            : "";
        throw new UnknownFluidException($"There is no fluid named '{key}'.{hint}");
    }

    /// <summary>One fluid. Its data are read on first use.</summary>
    /// <param name="Name">Canonical name.</param>
    /// <param name="Keys">Everything the fluid can be found by.</param>
    /// <param name="ReadJson">Returns the text of the data file.</param>
    /// <param name="LazyData">Reads the data at most once, even if several threads ask at the same time.</param>
    private sealed record Entry(
        string Name, ImmutableArray<string> Keys, Func<string> ReadJson, Lazy<FluidData> LazyData)
    {
        public FluidData Data => LazyData.Value;

        public static Entry FromArchive(FluidIndexEntry line)
        {
            return new Entry(
                line.Name,
                ListKeys(line.CasNumber, line.Name, line.Aliases),
                ReadJson,
                new Lazy<FluidData>(ReadData));

            string ReadJson() => DataArchive.ReadText(line.Path);

            FluidData ReadData()
            {
                DataNode file = DataNode.ParseAll(ReadJson(), line.FileName + ".json").Single();
                return DataCorrections.Apply(FluidReader.Read(file)) with { Added = new AddedModels(line.Name) };
            }
        }

        /// <summary>Reads a fluid added by the user at once, so that a mistake is reported at once.</summary>
        public static Entry FromUser(DataNode file)
        {
            FluidData data = DataCorrections.Apply(FluidReader.Read(file));
            FluidIdentity identity = data.Identity;
            return new Entry(
                identity.Name,
                ListKeys(identity.CasNumber, identity.Name, identity.Aliases),
                () => file.JsonText,
                new Lazy<FluidData>(data));
        }

        private static ImmutableArray<string> ListKeys(
            string casNumber, string name, ImmutableArray<string> aliases)
        {
            string[] names = [name, .. aliases];
            return [.. names.SelectMany(text => new[] { text, text.ToUpperInvariant() }).Prepend(casNumber).Distinct()];
        }
    }
}
