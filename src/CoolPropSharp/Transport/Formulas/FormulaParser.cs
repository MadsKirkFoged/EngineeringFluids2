using System.Collections.Immutable;
using System.Globalization;
using CoolPropSharp.Data;

namespace CoolPropSharp.Transport.Formulas;

/// <summary>Turns the text of a <see cref="Formula"/> into parts that can be evaluated.</summary>
/// <remarks>
/// A parser is used for one formula only. Each method reads one construct of the language and leaves the position
/// behind it. All errors are <see cref="FormatException"/>s; the caller knows the fluid and adds its name.
/// </remarks>
internal sealed class FormulaParser
{
    // How strongly the operators bind. A larger number is evaluated first.
    private const int WeakerThanAll = 0;
    private const int StrengthOfSum = 1;
    private const int StrengthOfProduct = 2;
    private const int StrengthOfMinusSign = 3;
    private const int StrengthOfPower = 4;

    private readonly FormulaData _data;
    private readonly List<FormulaToken> _tokens;
    private readonly List<FormulaPart> _definitions = [];

    /// <summary>Places of the state variables and definitions in <see cref="FormulaMemory.Variables"/>.</summary>
    private readonly Dictionary<string, int> _variables = [];

    private readonly HashSet<string> _unusedStateVariables;
    private int _position;

    /// <summary>The sum that is being read, or null outside of a sum.</summary>
    private SumInProgress? _sum;

    public FormulaParser(FormulaData data)
    {
        _data = data;
        foreach (string name in data.StateVariables)
        {
            DeclareStateVariable(name);
        }

        _unusedStateVariables = [.. data.StateVariables];
        _tokens = FormulaLexer.Split(data.Formula);
    }

    private FormulaToken Current => _tokens[_position];

    public Formula Parse()
    {
        SkipEmptyStatements();
        while (Current.IsName("let"))
        {
            ReadDefinition();
            SkipEmptyStatements();
        }

        FormulaPart result = ReadExpression(WeakerThanAll);
        SkipEmptyStatements();
        if (Current.Kind != TokenKind.EndOfText)
        {
            throw Unexpected("the end of the formula");
        }

        if (_unusedStateVariables.Count > 0)
        {
            throw new FormatException(
                $"the state variable '{_unusedStateVariables.First()}' is declared, but the formula does not use it");
        }

        return new Formula(_data.StateVariables.Length, [.. _definitions], result);
    }

    // ---- Statements ----

    private void DeclareStateVariable(string name)
    {
        if (!_variables.TryAdd(name, _variables.Count))
        {
            throw new FormatException($"the state variable '{name}' is declared twice");
        }

        if (_data.Constants.ContainsKey(name) || _data.Arrays.ContainsKey(name))
        {
            throw new FormatException($"'{name}' is both a state variable and a constant or a list");
        }
    }

    private void SkipEmptyStatements()
    {
        while (Current.Kind == TokenKind.EndOfStatement)
        {
            _position++;
        }
    }

    /// <summary>let name = expression</summary>
    private void ReadDefinition()
    {
        _position++;
        string name = ReadName();
        if (_data.StateVariables.Contains(name))
        {
            throw new FormatException($"the state variable '{name}' cannot be defined anew");
        }

        Expect('=');
        FormulaPart value = ReadExpression(WeakerThanAll);
        if (Current.Kind is not (TokenKind.EndOfStatement or TokenKind.EndOfText))
        {
            throw Unexpected($"the end of the definition of '{name}'");
        }

        // The name becomes known only now, so a definition cannot use itself.
        _variables[name] = _data.StateVariables.Length + _definitions.Count;
        _definitions.Add(value);
    }

    // ---- Expressions ----

    /// <summary>Reads operands and operators as long as the operators bind stronger than the one before.</summary>
    private FormulaPart ReadExpression(int strengthBefore)
    {
        FormulaPart left = ReadOperand();
        while (StrengthOfCurrentOperator() is { } strength && strength > strengthBefore)
        {
            char sign = Current.Text[0];
            _position++;

            // x^y^z is x^(y^z): the right side of a power may contain another power.
            FormulaPart right = ReadExpression(sign == '^' ? strength - 1 : strength);
            left = Combine(sign, left, right);
        }

        return left;
    }

    private int? StrengthOfCurrentOperator() => Current switch
    {
        { Kind: TokenKind.Sign, Text: "+" or "-" } => StrengthOfSum,
        { Kind: TokenKind.Sign, Text: "*" or "/" } => StrengthOfProduct,
        { Kind: TokenKind.Sign, Text: "^" } => StrengthOfPower,
        _ => null,
    };

    private static FormulaPart Combine(char sign, FormulaPart left, FormulaPart right) => sign switch
    {
        '+' => memory => left(memory) + right(memory),
        '-' => memory => left(memory) - right(memory),
        '*' => memory => left(memory) * right(memory),
        '/' => memory => left(memory) / right(memory),
        _ => memory => Math.Pow(left(memory), right(memory)),
    };

    private FormulaPart ReadOperand()
    {
        FormulaToken token = Current;
        _position++;
        switch (token)
        {
            case { Kind: TokenKind.Number }:
                double number = ReadNumber(token);
                return _ => number;

            case { Kind: TokenKind.Sign, Text: "-" }:
                FormulaPart negated = ReadExpression(StrengthOfMinusSign);
                return memory => -negated(memory);

            case { Kind: TokenKind.Sign, Text: "(" }:
                FormulaPart inner = ReadExpression(WeakerThanAll);
                Expect(')');
                return inner;

            case { Kind: TokenKind.Name }:
                return Current switch
                {
                    { Kind: TokenKind.Sign, Text: "(" } => token.Text == "sum" ? ReadSum() : ReadFunction(token.Text),
                    { Kind: TokenKind.Sign, Text: "[" } => ReadListElement(token.Text),
                    _ => FindValue(token.Text),
                };

            default:
                _position--;
                throw Unexpected("a number, a name or a bracket");
        }
    }

    private static double ReadNumber(FormulaToken token)
    {
        double number = double.Parse(token.Text, CultureInfo.InvariantCulture);
        string digits = token.Text.Split('e', 'E')[0];
        bool isLost = number == 0 && digits.Any(digit => digit is >= '1' and <= '9');
        return double.IsFinite(number) && !isLost
            ? number
            : throw new FormatException($"the number {token.Text} in column {token.Column} is too large or too small");
    }

    // ---- Names ----

    private FormulaPart FindValue(string name)
    {
        if (name == _sum?.IndexName)
        {
            return memory => memory.Index;
        }

        if (_variables.TryGetValue(name, out int place))
        {
            _unusedStateVariables.Remove(name);
            return memory => memory.Variables[place];
        }

        if (_data.Constants.TryGetValue(name, out double constant))
        {
            return _ => constant;
        }

        throw new FormatException(StateVariable.Exists(name)
            ? $"the state variable '{name}' must be declared"
            : $"the name '{name}' is unknown");
    }

    /// <summary>name[index]</summary>
    private FormulaPart ReadListElement(string name)
    {
        Expect('[');
        if (_sum is null || !Current.IsName(_sum.IndexName))
        {
            throw new FormatException($"the index of the list '{name}' must be that of a sum around it");
        }

        _position++;
        Expect(']');

        if (!_data.Arrays.TryGetValue(name, out ImmutableArray<double> list))
        {
            throw new FormatException($"the list '{name}' is unknown");
        }

        if (_sum.Length is { } length && length != list.Length)
        {
            throw new FormatException($"the list '{name}' has {list.Length} numbers, others in its sum have {length}");
        }

        _sum.Length = list.Length;
        return memory => list[memory.Index];
    }

    // ---- Functions ----

    /// <summary>name(expression) or pow(expression, expression)</summary>
    private FormulaPart ReadFunction(string name)
    {
        Expect('(');
        FormulaPart argument = ReadExpression(WeakerThanAll);
        if (name == "pow")
        {
            Expect(',');
            FormulaPart exponent = ReadExpression(WeakerThanAll);
            Expect(')');
            return Combine('^', argument, exponent);
        }

        Expect(')');
        Func<double, double> function = FindFunction(name);
        return memory => function(argument(memory));
    }

    private static Func<double, double> FindFunction(string name) => name switch
    {
        "exp" => Math.Exp,
        "ln" => Math.Log,
        "log10" => Math.Log10,
        "sqrt" => Math.Sqrt,
        "abs" => Math.Abs,
        "sinh" => Math.Sinh,
        "cosh" => Math.Cosh,
        "tanh" => Math.Tanh,
        "sin" => Math.Sin,
        "cos" => Math.Cos,
        "atan" => Math.Atan,
        _ => throw new FormatException($"the function '{name}' is unknown"),
    };

    /// <summary>sum(index: expression)</summary>
    private FormulaPart ReadSum()
    {
        if (_sum is not null)
        {
            throw new FormatException("a sum cannot contain another sum");
        }

        Expect('(');
        _sum = new SumInProgress(ReadName());
        Expect(':');
        FormulaPart summand = ReadExpression(WeakerThanAll);
        Expect(')');

        int count = _sum.Length ?? 0;
        _sum = null;
        if (count == 0)
        {
            throw new FormatException("a sum must contain a list that is not empty, otherwise its length is unknown");
        }

        return memory =>
        {
            double sum = 0;
            for (memory.Index = 0; memory.Index < count; memory.Index++)
            {
                sum += summand(memory);
            }

            return sum;
        };
    }

    // ---- Helpers ----

    private string ReadName()
    {
        if (Current.Kind != TokenKind.Name)
        {
            throw Unexpected("a name");
        }

        return _tokens[_position++].Text;
    }

    private void Expect(char sign)
    {
        if (!Current.IsSign(sign))
        {
            throw Unexpected($"'{sign}'");
        }

        _position++;
    }

    private FormatException Unexpected(string expected) => new(Current.Kind switch
    {
        TokenKind.EndOfText => $"{expected} was expected, but the formula ends",
        TokenKind.EndOfStatement => $"{expected} was expected in column {Current.Column}, but the statement ends",
        _ => $"{expected} was expected in column {Current.Column}, but there is '{Current.Text}'",
    });

    private sealed class SumInProgress(string indexName)
    {
        public string IndexName => indexName;

        /// <summary>Common length of the lists found so far, or null before the first one.</summary>
        public int? Length { get; set; }
    }
}
