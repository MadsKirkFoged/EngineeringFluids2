namespace ReferenceComparison.Libraries;

/// <summary>Answers questions about fluids: the original, our library, or a stand-in for tests.</summary>
internal interface ILibrary
{
    /// <summary>Never throws. A failure is an answer too, because the libraries must agree about failures.</summary>
    Answer Ask(Question question);
}

internal enum AnswerKind
{
    /// <summary>A finite number.</summary>
    Value,

    /// <summary>The library declined in the way it is supposed to decline.</summary>
    Refusal,

    /// <summary>The library broke its promise: it crashed or returned NaN or infinity.</summary>
    Broken,
}

/// <summary>What a library replied: a number, or the reason why there is none.</summary>
internal readonly record struct Answer(AnswerKind Kind, double Value, string Message)
{
    public static Answer Of(double value) => double.IsFinite(value)
        ? new Answer(AnswerKind.Value, value, "")
        : Broken($"returned {value} instead of reporting a failure");

    public static Answer Refused(string reason) => new(AnswerKind.Refusal, double.NaN, reason);

    public static Answer Broken(string reason) => new(AnswerKind.Broken, double.NaN, reason);

    public bool IsValue => Kind == AnswerKind.Value;

    public double? ValueOrNull => IsValue ? Value : null;

    public override string ToString() => Kind switch
    {
        AnswerKind.Value => Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        AnswerKind.Refusal => $"refused: {Message}",
        _ => $"BROKEN: {Message}",
    };
}
