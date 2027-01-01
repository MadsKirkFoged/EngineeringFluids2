using System.IO.Compression;
using System.Reflection;

namespace CoolPropSharp.Data;

/// <summary>
/// The compressed copy of the <c>data</c> folder inside the library.
/// </summary>
/// <remarks>
/// Each call opens the archive anew. That takes far less time than reading a file from it and makes the class safe
/// for several threads without a lock.
/// </remarks>
internal static class DataArchive
{
    private const string ResourceName = "CoolPropSharp.data.zip";

    /// <summary>Reads a file as text.</summary>
    /// <param name="path">Path below the data folder with forward slashes, for example "fluids/Water.json".</param>
    public static string ReadText(string path)
    {
        using ZipArchive archive = Open();
        ZipArchiveEntry entry = archive.GetEntry(path)
            ?? throw new FileNotFoundException($"The library contains no data file '{path}'.", path);

        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    /// <summary>Lists the paths of all files in a folder, for example "fluids".</summary>
    public static IReadOnlyList<string> ListFiles(string folder)
    {
        using ZipArchive archive = Open();
        return
        [
            .. archive.Entries
                .Select(entry => entry.FullName)
                .Where(path => path.StartsWith(folder + "/", StringComparison.Ordinal)),
        ];
    }

    private static ZipArchive Open()
    {
        Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The library was built without its data ({ResourceName}).");
        return new ZipArchive(resource, ZipArchiveMode.Read);
    }
}
