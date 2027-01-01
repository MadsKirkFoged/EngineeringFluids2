namespace ReferenceComparison.Libraries;

/// <summary>
/// A fluid whose properties are interpolated in tables, for example <c>BICUBIC&amp;HEOS::Water?{"grid": ...}</c>. Its text
/// takes the place of the name of a fluid in a question.
/// </summary>
/// <param name="Method">BICUBIC, TTSE or SVDSBTL.</param>
/// <param name="Source">The equations that the tables are calculated with, for example HEOS.</param>
/// <param name="Name">The name of the fluid.</param>
/// <param name="Options">The size of the tables as JSON text, or an empty text for the usual size.</param>
internal sealed record TableFluid(string Method, string Source, string Name, string Options = "")
{
    public const string Bicubic = "BICUBIC";
    public const string TaylorSeries = "TTSE";
    public const string Surfaces = "SVDSBTL";

    private static readonly string[] s_methods = [Bicubic, TaylorSeries, Surfaces];

    /// <summary>Whether the method stores the values and derivatives at the points of a grid.</summary>
    public bool IsGrid => Method != Surfaces;

    /// <summary>The fluid as the original knows it without tables, for example "Water" or "IF97::Water".</summary>
    public string WithoutTables => Source == "HEOS" ? Name : $"{Source}::{Name}";

    public static bool IsTable(string fluid) =>
        s_methods.Any(method => fluid.StartsWith($"{method}&", StringComparison.Ordinal));

    /// <summary>Reads the text of a table.</summary>
    public static TableFluid Parse(string fluid)
    {
        string[] parts = fluid.Split("::", count: 2);
        string[] backends = parts[0].Split('&', count: 2);
        int options = parts[1].IndexOf('?');
        return options < 0
            ? new TableFluid(backends[0], backends[1], parts[1])
            : new TableFluid(backends[0], backends[1], parts[1][..options], parts[1][options..]);
    }

    public override string ToString() => $"{Method}&{Source}::{Name}{Options}";
}
