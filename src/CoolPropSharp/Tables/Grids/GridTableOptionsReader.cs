using System.Text.Json;
using static CoolPropSharp.Tables.JsonOptions;

namespace CoolPropSharp.Tables.Grids;

/// <summary>Reads <see cref="GridTableOptions"/> from the JSON text of a fluid string.</summary>
internal static class GridTableOptionsReader
{
    /// <param name="json">A JSON object such as <c>{"grid": {"Nx": 100, "Ny": 50}}</c>, or null.</param>
    /// <param name="usual">What holds for everything that the text does not mention.</param>
    /// <exception cref="InvalidTableOptionsException">The text is not valid.</exception>
    public static GridTableOptions Read(string? json, GridTableOptions usual) =>
        json is null ? usual : JsonOptions.Read(json, root => ReadOptions(root, usual));

    private static GridTableOptions ReadOptions(JsonElement json, GridTableOptions options)
    {
        foreach (JsonProperty member in MembersOf(json, "The options"))
        {
            options = member.Name switch
            {
                "schema" => WholeNumber(member) == 1 ? options : throw Wrong(member, "1"),
                "grid" => ReadGrid(member, options),
                _ => throw Unknown(member),
            };
        }

        options.Validate();
        return options;
    }

    private static GridTableOptions ReadGrid(JsonProperty grid, GridTableOptions options)
    {
        int? columns = null;
        int? rows = null;
        foreach (JsonProperty member in MembersOf(grid.Value, grid.Name))
        {
            _ = member.Name switch
            {
                "Nx" => columns = WholeNumber(member),
                "Ny" => rows = WholeNumber(member),
                _ => throw Unknown(member),
            };
        }

        return columns is { } x && rows is { } y
            ? options with { ColumnCount = x, RowCount = y }
            : throw new InvalidTableOptionsException("The grid needs both \"Nx\" and \"Ny\".");
    }
}
