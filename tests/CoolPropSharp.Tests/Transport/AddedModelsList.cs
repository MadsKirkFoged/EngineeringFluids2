using System.Text.Json;
using CoolPropSharp.Data;

namespace CoolPropSharp.Tests.Transport;

/// <summary>What the files with added models contain, read without the reader of the library.</summary>
internal static class AddedModelsList
{
    /// <summary>The files in data/transport, without extension.</summary>
    public static IReadOnlyList<string> Files { get; } = ["nistir-8209", "newer-models"];

    /// <summary>Settings with which the added models replace those of CoolProp.</summary>
    public static PureFluidOptions Newer { get; } =
        PureFluidOptions.Default with { UseNewerTransportModels = true };

    /// <summary>The fluids of a file, with their entries.</summary>
    public static IEnumerable<JsonProperty> Entries(string file) =>
        JsonDocument.Parse(DataArchive.ReadText($"transport/{file}.json"))
            .RootElement.GetProperty("fluids").EnumerateObject();

    /// <summary>The names of all fluids that have at least one added model.</summary>
    public static IEnumerable<string> Fluids { get; } =
        [.. Files.SelectMany(Entries).Select(entry => entry.Name).Distinct()];
}
