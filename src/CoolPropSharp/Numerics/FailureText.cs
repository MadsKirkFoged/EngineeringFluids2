using System.Runtime.CompilerServices;

namespace CoolPropSharp.Numerics;

/// <summary>
/// The name of the quantity that a search looked for, as an <see cref="InvariantText"/> that is only written when the search
/// failed. Writing two numbers takes as long as finding a density, and the text is hardly ever needed.
/// </summary>
[InterpolatedStringHandler]
internal ref struct FailureText
{
    private InvariantText _text;

    /// <summary>Called by the compiler.</summary>
    /// <param name="literalLength">Number of characters between the values.</param>
    /// <param name="formattedCount">Number of values.</param>
    /// <param name="result">The outcome of the search.</param>
    /// <param name="isNeeded">Tells the compiler whether to append anything.</param>
    public FailureText(int literalLength, int formattedCount, RootResult result, out bool isNeeded)
    {
        isNeeded = !result.Found;
        _text = isNeeded ? new InvariantText(literalLength, formattedCount) : default;
    }

    /// <summary>Called by the compiler for the text between two values.</summary>
    public void AppendLiteral(string text) => _text.AppendLiteral(text);

    /// <summary>Called by the compiler for a value.</summary>
    public void AppendFormatted<T>(T value) => _text.AppendFormatted(value);

    /// <summary>The whole text. It can be read only once, and only if the search failed.</summary>
    public override string ToString() => _text.ToString();
}
