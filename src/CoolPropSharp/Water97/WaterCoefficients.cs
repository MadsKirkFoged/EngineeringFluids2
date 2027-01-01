using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Water97;

/// <summary>
/// Reads the files in <c>data/water97</c>. Each file names the IAPWS document and the table its numbers come from.
/// </summary>
internal static class WaterCoefficients
{
    /// <param name="name">Name of the file without folder and extension.</param>
    public static DataNode Read(string name) =>
        DataNode.ParseAll(DataArchive.ReadText($"water97/{name}.json"), $"{name}.json").Single();

    /// <summary>Reads a list of objects that each have a name. The result finds them by this name.</summary>
    /// <param name="file">Name of the file without folder and extension.</param>
    /// <param name="list">The member that contains the list.</param>
    /// <param name="read">Turns an object of the list into an equation.</param>
    public static Dictionary<string, T> ReadNamed<T>(string file, string list, Func<DataNode, T> read) =>
        Read(file).Children(list).ToDictionary(node => node.Text("name"), read);
}
