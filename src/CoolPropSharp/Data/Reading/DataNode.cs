using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;

namespace CoolPropSharp.Data.Reading;

/// <summary>
/// An object in a JSON data file. It knows its place in the file, so every error says exactly what is wrong where.
/// </summary>
/// <remarks>
/// Names are case-sensitive, and they have to be: some objects contain both "A" and "a". Members that nobody asks
/// for, such as units and notes, are ignored.
/// </remarks>
internal readonly struct DataNode
{
    private readonly JsonElement _element;

    private DataNode(JsonElement element, string path)
    {
        _element = element;
        Path = path;
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw Error($"an object was expected, but there is {Describe(element)}");
        }
    }

    /// <summary>Place in the file, for example "Water.json: EOS[0].alphar[2]".</summary>
    public string Path { get; }

    /// <summary>The unchanged text of this object.</summary>
    public string JsonText => _element.GetRawText();

    /// <param name="json">A JSON object, or an array of objects.</param>
    /// <param name="source">Name of the file, used in error messages.</param>
    public static ImmutableArray<DataNode> ParseAll(string json, string source)
    {
        JsonElement root;
        try
        {
            root = JsonElement.Parse(json);
        }
        catch (JsonException error)
        {
            throw new InvalidFluidDataException($"{source} is not valid JSON: {error.Message}", error);
        }

        return root.ValueKind == JsonValueKind.Array
            ? ListItems(root, source)
            : [new DataNode(root, source)];
    }

    public bool Has(string name) => _element.TryGetProperty(name, out _);

    /// <summary>True when the member exists and is an object.</summary>
    public bool IsObject(string name) =>
        _element.TryGetProperty(name, out JsonElement member) && member.ValueKind == JsonValueKind.Object;

    // ---- Single values ----

    public double Number(string name) =>
        TryNumber(name) ?? throw Error($"\"{name}\" must be a number, but is {Describe(Member(name))}");

    /// <summary>Reads a number that others are divided by, such as a critical temperature.</summary>
    public double PositiveNumber(string name)
    {
        double value = Number(name);
        return value > 0 && double.IsFinite(value)
            ? value
            : throw Error($"\"{name}\" must be positive, but is {Describe(Member(name))}");
    }

    /// <summary>Returns null when the member is absent. A member of the wrong type is an error.</summary>
    public double? OptionalNumber(string name) => Has(name) ? Number(name) : null;

    /// <summary>Returns null when the member is absent or is not a number.</summary>
    public double? TryNumber(string name) =>
        _element.TryGetProperty(name, out JsonElement member) && member.ValueKind == JsonValueKind.Number
            ? member.GetDouble()
            : null;

    public string Text(string name) =>
        TryText(name) ?? throw Error($"\"{name}\" must be a text, but is {Describe(Member(name))}");

    /// <summary>Returns null when the member is absent. A member of the wrong type is an error.</summary>
    public string? OptionalText(string name) => Has(name) ? Text(name) : null;

    /// <summary>Returns null when the member is absent or is not a text.</summary>
    public string? TryText(string name) =>
        _element.TryGetProperty(name, out JsonElement member) && member.ValueKind == JsonValueKind.String
            ? member.GetString()
            : null;

    public bool Flag(string name) => Member(name).ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw Error($"\"{name}\" must be true or false, but is {Describe(Member(name))}"),
    };

    // ---- Lists ----

    public ImmutableArray<double> Numbers(string name) => ReadNumbers(Member(name), name);

    /// <summary>Reads a table: a list of rows, each a list of numbers.</summary>
    public ImmutableArray<ImmutableArray<double>> Table(string name)
    {
        JsonElement member = Member(name);
        if (member.ValueKind != JsonValueKind.Array)
        {
            throw Error($"\"{name}\" must be a table, but is {Describe(member)}");
        }

        var rows = ImmutableArray.CreateBuilder<ImmutableArray<double>>(member.GetArrayLength());
        foreach (JsonElement row in member.EnumerateArray())
        {
            rows.Add(ReadNumbers(row, $"{name}[{rows.Count}]"));
        }

        return rows.MoveToImmutable();
    }

    public ImmutableArray<string> Texts(string name)
    {
        JsonElement member = Member(name);
        if (member.ValueKind != JsonValueKind.Array
            || member.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String))
        {
            throw Error($"\"{name}\" must be a list of texts");
        }

        return [.. member.EnumerateArray().Select(item => item.GetString()!)];
    }

    /// <summary>
    /// Reads lists of equal length side by side. The values of the first list become the first argument of
    /// <paramref name="createRow"/>, and so on.
    /// </summary>
    public ImmutableArray<TRow> Rows<TRow>(CoefficientRow.Reader<TRow> createRow, params string[] columns)
    {
        ImmutableArray<double>[] lists = Array.ConvertAll(columns, Numbers);
        int count = lists[0].Length;
        for (int k = 1; k < lists.Length; k++)
        {
            if (lists[k].Length != count)
            {
                throw Error($"\"{columns[0]}\" has {count} numbers, but \"{columns[k]}\" has {lists[k].Length}");
            }
        }

        var rows = ImmutableArray.CreateBuilder<TRow>(count);
        for (int row = 0; row < count; row++)
        {
            rows.Add(createRow(new CoefficientRow(columns, lists, row)));
        }

        return rows.MoveToImmutable();
    }

    /// <summary>Reads a list of factors and a list of exponents of equal length.</summary>
    public ImmutableArray<PowerCoefficients> Powers(string factors, string exponents) =>
        Rows(row => new PowerCoefficients(row[factors], row[exponents]), factors, exponents);

    // ---- Objects ----

    public DataNode Child(string name) => new(Member(name), PathOf(name));

    /// <summary>Returns null when the member is absent.</summary>
    public DataNode? OptionalChild(string name) => Has(name) ? Child(name) : null;

    public ImmutableArray<DataNode> Children(string name)
    {
        JsonElement member = Member(name);
        return member.ValueKind == JsonValueKind.Array
            ? ListItems(member, PathOf(name))
            : throw Error($"\"{name}\" must be a list, but is {Describe(member)}");
    }

    /// <summary>
    /// Returns the first object of a list, or the object itself when there is no list. The files list alternative
    /// models this way, and only the first one is used. Returns null when the member is absent.
    /// </summary>
    public DataNode? FirstChild(string name)
    {
        if (!Has(name))
        {
            return null;
        }

        JsonElement member = Member(name);
        if (member.ValueKind != JsonValueKind.Array)
        {
            return Child(name);
        }

        return member.GetArrayLength() > 0
            ? new DataNode(member[0], $"{PathOf(name)}[0]")
            : throw Error($"\"{name}\" is an empty list");
    }

    /// <summary>Reads an object whose members are numbers.</summary>
    public FrozenDictionary<string, double> NamedNumbers(string name)
    {
        DataNode child = Child(name);
        return child._element.EnumerateObject()
            .ToFrozenDictionary(member => member.Name, member => child.Number(member.Name));
    }

    /// <summary>Reads an object whose members are lists of numbers.</summary>
    public FrozenDictionary<string, ImmutableArray<double>> NamedLists(string name)
    {
        DataNode child = Child(name);
        return child._element.EnumerateObject()
            .ToFrozenDictionary(member => member.Name, member => child.Numbers(member.Name));
    }

    /// <summary>Creates an error that says where in the file the problem is.</summary>
    public InvalidFluidDataException Error(string problem) => new($"{Path}: {problem}.");

    /// <inheritdoc cref="Error(string)"/>
    public InvalidFluidDataException Error(InvariantText problem) => Error(problem.ToString());

    private static ImmutableArray<DataNode> ListItems(JsonElement list, string path)
    {
        var items = ImmutableArray.CreateBuilder<DataNode>(list.GetArrayLength());
        foreach (JsonElement item in list.EnumerateArray())
        {
            items.Add(new DataNode(item, $"{path}[{items.Count}]"));
        }

        return items.MoveToImmutable();
    }

    private static string Describe(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => "an object",
        JsonValueKind.Array => "a list",
        _ => element.GetRawText(),
    };

    private JsonElement Member(string name) =>
        _element.TryGetProperty(name, out JsonElement member) ? member : throw Error($"\"{name}\" is missing");

    private string PathOf(string name) => Path.Contains(": ") ? $"{Path}.{name}" : $"{Path}: {name}";

    private ImmutableArray<double> ReadNumbers(JsonElement list, string name)
    {
        if (list.ValueKind != JsonValueKind.Array)
        {
            throw Error($"\"{name}\" must be a list of numbers, but is {Describe(list)}");
        }

        var numbers = ImmutableArray.CreateBuilder<double>(list.GetArrayLength());
        foreach (JsonElement item in list.EnumerateArray())
        {
            numbers.Add(item.ValueKind == JsonValueKind.Number
                ? item.GetDouble()
                : throw Error($"\"{name}\" must contain only numbers, but contains {Describe(item)}"));
        }

        return numbers.MoveToImmutable();
    }
}

/// <summary>One row of a table of coefficients whose columns are separate lists in the file.</summary>
internal readonly struct CoefficientRow(string[] columns, ImmutableArray<double>[] lists, int row)
{
    /// <summary>Turns a row into an object with named members.</summary>
    public delegate TRow Reader<out TRow>(CoefficientRow row);

    /// <summary>The number in the column with this name.</summary>
    public double this[string column]
    {
        get
        {
            int index = Array.IndexOf(columns, column);
            return index >= 0
                ? lists[index][row]
                : throw new ArgumentException($"Column '{column}' was not requested.", nameof(column));
        }
    }
}
