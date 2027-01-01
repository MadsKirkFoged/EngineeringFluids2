using System.Text.Json;
using static CoolPropSharp.Tables.JsonOptions;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Reads <see cref="SurfaceOptions"/> from the JSON text of a fluid string.</summary>
/// <remarks>
/// The names are those of the original. Some of them, "schema", "properties", "tolerance" and "metric", have no effect
/// there, although it accepts and checks them. The same happens here. Everything unknown is an error, because a
/// misspelled option would otherwise go unnoticed.
/// </remarks>
internal sealed class SurfaceOptionsReader
{
    private readonly Func<string, FluidModel> _findSource;
    private bool _isPrebuilt;

    private SurfaceOptionsReader(Func<string, FluidModel> findSource)
    {
        _findSource = findSource;
    }

    /// <param name="json">A JSON object, or null for the default.</param>
    /// <param name="findSource">
    /// Returns the model of the fluid for the name of a backend, such as "HEOS". Only needed when the states next to
    /// the critical point shall come from another backend.
    /// </param>
    /// <returns>
    /// The options, and whether <see cref="SurfaceModel.Prepare"/> shall calculate all tables at once.
    /// </returns>
    /// <exception cref="InvalidTableOptionsException">The text is not valid.</exception>
    public static (SurfaceOptions Options, bool IsPrebuilt) Read(string? json, Func<string, FluidModel> findSource)
    {
        if (json is null)
        {
            return (SurfaceOptions.Default, false);
        }

        return JsonOptions.Read(json, root =>
        {
            var reader = new SurfaceOptionsReader(findSource);
            SurfaceOptions options = reader.ReadOptions(root);
            options.Validate();
            return (options, reader._isPrebuilt);
        });
    }

    private SurfaceOptions ReadOptions(JsonElement json)
    {
        SurfaceOptions options = SurfaceOptions.Default;
        foreach (JsonProperty member in MembersOf(json, "The options"))
        {
            options = member.Name switch
            {
                "schema" => WholeNumber(member) == 1 ? options : throw Wrong(member, "1"),
                "prebuild" => ReadPrebuild(options, member),
                "pmin" => options with { MinimumPressure = Number(member) },
                "grid" => ReadGrid(options, member),
                "properties" => CheckProperties(options, member),
                "critical_patch" => options with { CriticalPatch = ReadPatch(member) },
                _ => throw Unknown(member),
            };
        }

        return options;
    }

    private SurfaceOptions ReadPrebuild(SurfaceOptions options, JsonProperty member)
    {
        _isPrebuilt = Flag(member);
        return options;
    }

    private static SurfaceOptions ReadGrid(SurfaceOptions options, JsonProperty grid)
    {
        foreach (JsonProperty member in MembersOf(grid.Value, grid.Name))
        {
            options = member.Name switch
            {
                "NT" => options with { NodesAcross = WholeNumber(member) },
                "NR" => options with { NodesAlong = WholeNumber(member) },
                "rank" => options with { Rank = WholeNumber(member) },
                _ => throw Unknown(member),
            };
        }

        return options;
    }

    private static SurfaceOptions CheckProperties(SurfaceOptions options, JsonProperty properties)
    {
        foreach (JsonProperty member in MembersOf(properties.Value, properties.Name))
        {
            _ = member.Name == "transport" ? OneOf(member, "auto", "on", "off") : throw Unknown(member);
        }

        return options;
    }

    private CriticalPatchOptions ReadPatch(JsonProperty patch)
    {
        var options = new CriticalPatchOptions();
        foreach (JsonProperty member in MembersOf(patch.Value, patch.Name))
        {
            options = member.Name switch
            {
                "mode" => options with { Mode = ReadMode(member) },
                "source" => options with { Source = ReadSource(member) },
                "bbox" => options with { Box = ReadBox(member) },
                "tolerance" => Number(member) > 0 ? options : throw Wrong(member, "a positive number"),
                "metric" => OneOf(member, "D", "A", "H") is not null ? options : throw Unknown(member),
                _ => throw Unknown(member),
            };
        }

        return options;
    }

    private static CriticalPatchMode ReadMode(JsonProperty member) => OneOf(member, "auto", "off", "fixed") switch
    {
        "auto" => CriticalPatchMode.Automatic,
        "off" => CriticalPatchMode.Off,
        _ => CriticalPatchMode.Fixed,
    };

    private FluidModel? ReadSource(JsonProperty member) =>
        member.Value.ValueKind == JsonValueKind.Null ? null : _findSource(OneOf(member, "HEOS", "IF97", "REFPROP"));

    private static CriticalPatchBox? ReadBox(JsonProperty member)
    {
        if (member.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        const string Expected = "a list of four numbers: lowest and highest temperature, lowest and highest pressure";
        if (member.Value.ValueKind != JsonValueKind.Array
            || member.Value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.Number))
        {
            throw Wrong(member, Expected);
        }

        double[] limits = [.. member.Value.EnumerateArray().Select(item => item.GetDouble())];
        return limits.Length == 4
            ? new CriticalPatchBox(limits[0], limits[1], limits[2], limits[3])
            : throw Wrong(member, Expected);
    }
}
