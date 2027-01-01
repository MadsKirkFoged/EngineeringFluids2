using System.Text.Json;

namespace CoolPropSharp.Tables;

/// <summary>Reads the JSON text with the options of tables in a fluid string.</summary>
/// <remarks>Everything unknown is an error, because a misspelled option would otherwise go unnoticed.</remarks>
internal static class JsonOptions
{
    /// <summary>Reads a text and explains what is wrong with it.</summary>
    /// <typeparam name="T">The options.</typeparam>
    /// <param name="json">A JSON object.</param>
    /// <param name="convert">
    /// Makes the options from it. It throws an <see cref="InvalidTableOptionsException"/> for a mistake.
    /// </param>
    /// <exception cref="InvalidTableOptionsException">The text is not valid. The message quotes it.</exception>
    public static T Read<T>(string json, Func<JsonElement, T> convert)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return convert(document.RootElement);
        }
        catch (Exception problem) when (problem is JsonException or InvalidTableOptionsException
            or InvalidOperationException) // For half of a surrogate pair, such as "\ud800", in a name or a text.
        {
            throw new InvalidTableOptionsException(
                $"The options '{json}' of the tables cannot be used. {problem.Message}", problem);
        }
    }

    /// <param name="json">The object.</param>
    /// <param name="name">Its name, for the error message.</param>
    public static JsonElement.ObjectEnumerator MembersOf(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object
            ? json.EnumerateObject()
            : throw new InvalidTableOptionsException($"{name} must be a JSON object.");

    public static double Number(JsonProperty member) =>
        member.Value.ValueKind == JsonValueKind.Number ? member.Value.GetDouble() : throw Wrong(member, "a number");

    public static int WholeNumber(JsonProperty member) =>
        Number(member) is var number && number == Math.Round(number) && Math.Abs(number) <= int.MaxValue
            ? (int)number
            : throw Wrong(member, "a whole number");

    public static bool Flag(JsonProperty member) =>
        member.Value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? member.Value.GetBoolean()
            : throw Wrong(member, "true or false");

    public static string OneOf(JsonProperty member, params string[] choices) =>
        member.Value.ValueKind == JsonValueKind.String && choices.Contains(member.Value.GetString())
            ? member.Value.GetString()!
            : throw Wrong(member, string.Join(", ", choices));

    public static InvalidTableOptionsException Wrong(JsonProperty member, string expected) =>
        new($"\"{member.Name}\" is {member.Value.GetRawText()}, but must be {expected}.");

    public static InvalidTableOptionsException Unknown(JsonProperty member) => new($"There is no option \"{member.Name}\".");
}
