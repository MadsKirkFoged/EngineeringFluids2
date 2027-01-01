namespace CoolPropSharp.Transport.Formulas;

/// <summary>The kinds of words and signs of the formula language.</summary>
internal enum TokenKind
{
    /// <summary>A decimal number, for example 1.5e-3.</summary>
    Number,

    /// <summary>The name of a variable, constant, list or function, or the word "let" or "sum".</summary>
    Name,

    /// <summary>An operator, a bracket, a comma, a colon or an equals sign.</summary>
    Sign,

    /// <summary>A line break or a semicolon.</summary>
    EndOfStatement,

    /// <summary>The end of the text.</summary>
    EndOfText,
}

/// <summary>A word or sign of a formula.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Text">How it is written.</param>
/// <param name="Column">Its place in the text, counted from 1.</param>
internal readonly record struct FormulaToken(TokenKind Kind, string Text, int Column)
{
    public bool IsSign(char sign) => Kind == TokenKind.Sign && Text[0] == sign;

    public bool IsName(string name) => Kind == TokenKind.Name && Text == name;
}
