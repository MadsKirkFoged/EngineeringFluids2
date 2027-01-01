using System.Text.RegularExpressions;

namespace CoolPropSharp.Transport.Formulas;

/// <summary>Splits the text of a formula into words and signs.</summary>
internal static partial class FormulaLexer
{
    /// <summary>
    /// One alternative per kind of token. White space is allowed between them. An "e" that no digits follow is not a
    /// part of the number.
    /// </summary>
    [GeneratedRegex(
        """
        \G [\ \t\r]* (
            (?<Number> ([0-9]+ (\.[0-9]*)? | \.[0-9]+) ([eE][+-]?[0-9]+)? )
          | (?<Name> [A-Za-z_][A-Za-z_0-9]* )
          | (?<Sign> [-+*/^()\[\],:=] )
          | (?<EndOfStatement> [\n;] )
          | (?<EndOfText> \z )
        )
        """,
        RegexOptions.IgnorePatternWhitespace | RegexOptions.ExplicitCapture)]
    private static partial Regex TokenPattern { get; }

    /// <exception cref="FormatException">The text contains something else.</exception>
    public static List<FormulaToken> Split(string text)
    {
        var tokens = new List<FormulaToken>();
        int position = 0;
        do
        {
            Match match = TokenPattern.Match(text, position);
            if (!match.Success)
            {
                throw new FormatException($"there is an unexpected character after column {position}");
            }

            TokenKind kind = Enum.GetValues<TokenKind>().First(kind => match.Groups[kind.ToString()].Success);
            Group token = match.Groups[kind.ToString()];
            tokens.Add(new FormulaToken(kind, token.Value, token.Index + 1));
            position = match.Index + match.Length;
        }
        while (tokens[^1].Kind != TokenKind.EndOfText);

        return tokens;
    }
}
