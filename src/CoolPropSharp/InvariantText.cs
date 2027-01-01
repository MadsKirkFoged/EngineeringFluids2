using System.Globalization;
using System.Runtime.CompilerServices;

namespace CoolPropSharp;

/// <summary>
/// A text with values in it that reads the same on every computer. An ordinary interpolated string writes 0.5 as "0,5" where
/// the user's language has a decimal comma, which is confusing in an English sentence.
/// </summary>
/// <remarks>
/// The compiler creates it from an interpolated string wherever this type is expected, for example by the exceptions of this
/// library. If a text consists of several parts, each of them needs a $, also one without values. Otherwise the compiler
/// chooses an ordinary string.
/// </remarks>
[InterpolatedStringHandler]
internal ref struct InvariantText
{
    private DefaultInterpolatedStringHandler _text;

    /// <summary>Called by the compiler.</summary>
    public InvariantText(int literalLength, int formattedCount) =>
        _text = new DefaultInterpolatedStringHandler(literalLength, formattedCount, CultureInfo.InvariantCulture);

    /// <summary>Returns an interpolated string as a string.</summary>
    public static string Of(InvariantText text) => text.ToString();

    /// <summary>Called by the compiler for the text between two values.</summary>
    public void AppendLiteral(string text) => _text.AppendLiteral(text);

    /// <summary>Called by the compiler for a value.</summary>
    public void AppendFormatted<T>(T value) => _text.AppendFormatted(value);

    /// <summary>Called by the compiler for a value with a format.</summary>
    public void AppendFormatted<T>(T value, string? format) => _text.AppendFormatted(value, format);

    /// <summary>The whole text. It can be read only once.</summary>
    public override string ToString() => _text.ToStringAndClear();
}
