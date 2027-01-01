using System.Buffers.Binary;
using System.IO.Compression;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Text.Json.Nodes;

namespace ReferenceComparison.Libraries;

/// <summary>
/// Loads CoolPropSharp with the numbers of the original where its data were corrected. Every property of the fluids
/// concerned would differ otherwise, and an error of ours could hide behind that.
/// </summary>
/// <remarks>
/// The data are a ZIP archive inside the library. It is changed in memory before the library is loaded, so the code under
/// test is exactly the code that users get. The build puts the library into a folder of its own, because .NET would load it
/// unchanged if it were beside the program.
/// </remarks>
internal static class LibraryWithOriginalNumbers
{
    private const string LibraryFile = "library/CoolPropSharp.dll";
    private const string ArchiveName = "CoolPropSharp.data.zip";

    /// <summary>The archive has to fit into its old place, and this file is not needed to calculate anything.</summary>
    private const string UnneededFile = "NOTICE.md";

    /// <summary>Must be called before anything else uses a type of CoolPropSharp.</summary>
    /// <exception cref="InvalidDataException">The data do not have a number that should be replaced.</exception>
    public static void Load()
    {
        byte[] library = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, LibraryFile));
        ReplaceArchive(library, WithOriginalNumbers);
        Assembly loaded = AssemblyLoadContext.Default.LoadFromStream(new MemoryStream(library));
        AssemblyLoadContext.Default.Resolving += (_, name) => name.Name == loaded.GetName().Name ? loaded : null;
    }

    /// <summary>A resource is stored as its length in four bytes, followed by its contents.</summary>
    private static void ReplaceArchive(byte[] library, Func<byte[], byte[]> change)
    {
        Span<byte> resource = library.AsSpan(PositionOfArchive(library));
        Span<byte> contents = resource[sizeof(int)..][..BinaryPrimitives.ReadInt32LittleEndian(resource)];
        byte[] changed = change(contents.ToArray());
        if (changed.Length > contents.Length)
        {
            throw new InvalidDataException("The data with the numbers of the original do not fit into the library.");
        }

        BinaryPrimitives.WriteInt32LittleEndian(resource, changed.Length);
        changed.CopyTo(contents);
    }

    private static int PositionOfArchive(byte[] library)
    {
        using var file = new PEReader(new MemoryStream(library));
        MetadataReader metadata = file.GetMetadataReader();
        ManifestResource archive = metadata.ManifestResources.Select(metadata.GetManifestResource)
            .Single(resource => metadata.GetString(resource.Name) == ArchiveName);
        PEHeaders headers = file.PEHeaders;
        return headers.TryGetDirectoryOffset(headers.CorHeader!.ResourcesDirectory, out int start)
            ? start + (int)archive.Offset
            : throw new InvalidDataException($"{LibraryFile} contains no data.");
    }

    private static byte[] WithOriginalNumbers(byte[] archive)
    {
        using var stream = new MemoryStream();
        stream.Write(archive);
        using (var files = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            files.GetEntry(UnneededFile)?.Delete();
            foreach (IGrouping<string, CorrectedNumber> numbers in CorrectedNumber.All.GroupBy(number => number.File))
            {
                ReplaceNumbers(files, numbers.Key, numbers);
            }
        }

        return stream.ToArray();
    }

    private static void ReplaceNumbers(ZipArchive files, string file, IEnumerable<CorrectedNumber> numbers)
    {
        ZipArchiveEntry entry = files.GetEntry(file)
            ?? throw new InvalidDataException($"The library has no file {file}, see {nameof(CorrectedNumber)}.");
        JsonNode contents;
        using (Stream old = entry.Open())
        {
            contents = JsonNode.Parse(old)!;
        }

        foreach (CorrectedNumber number in numbers)
        {
            Replace(contents, number);
        }

        entry.Delete();
        using var writer = new StreamWriter(files.CreateEntry(file, CompressionLevel.SmallestSize).Open());
        writer.Write(contents.ToJsonString());
    }

    private static void Replace(JsonNode contents, CorrectedNumber number)
    {
        string[] steps = number.Path.Split('/');
        JsonNode? parent = steps[..^1].Aggregate((JsonNode?)contents, Child);
        JsonNode? found = Child(parent, steps[^1]);
        if (found is null || !JsonNode.DeepEquals(found, JsonNode.Parse(number.Ours)))
        {
            throw new InvalidDataException(
                $"{number.File} should have {number.Ours} at {number.Path}, but has {found?.ToJsonString() ?? "nothing"}. "
                + $"If the data were changed on purpose, correct the list in {nameof(CorrectedNumber)}.");
        }

        if (number.Original is null)
        {
            parent!.AsObject().Remove(steps[^1]);
        }
        else
        {
            found.ReplaceWith(JsonNode.Parse(number.Original));
        }
    }

    /// <summary>The part of an object or a list that a step of a path leads to, or null if there is none.</summary>
    private static JsonNode? Child(JsonNode? parent, string step) => parent switch
    {
        JsonObject properties => properties[step],
        JsonArray list when int.TryParse(step, out int index) => index < list.Count ? list[index] : null,
        JsonArray list => RecordOf(list, step.Split('=')),
        _ => null,
    };

    private static JsonNode? RecordOf(JsonArray list, string[] nameAndValue) =>
        list.SingleOrDefault(record => record?[nameAndValue[0]]?.ToString() == nameAndValue[1]);
}
