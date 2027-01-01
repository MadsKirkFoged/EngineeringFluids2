using CoolPropSharp.Data;

namespace CoolPropSharp.Transport.Formulas;

/// <summary>
/// A correlation written as text in a data file, for example
/// <code>
/// let Tr = T/Tc
/// 1e-6*sum(i: n[i]*Tr^t[i])
/// </code>
/// </summary>
/// <remarks>
/// <para>
/// Any number of definitions with "let" is followed by one expression, the result. A new line or a semicolon ends a
/// definition. A name is, in this order: an earlier definition, a state variable, or a constant.
/// </para>
/// <para>
/// The operators are those of mathematics. The power binds strongest, also before a minus sign: -x^2 is -(x²). Several
/// powers are evaluated from the right: x^y^z is x^(y^z). A sum runs over all elements of the lists in it. Its index
/// starts at 0 and can be used as a number.
/// </para>
/// </remarks>
internal sealed class Formula
{
    private readonly FormulaPart[] _definitions;
    private readonly FormulaPart _result;
    private readonly int _stateVariableCount;

    /// <param name="stateVariableCount">How many state variables the formula uses.</param>
    /// <param name="definitions">The definitions with "let" in their order.</param>
    /// <param name="result">The final expression.</param>
    public Formula(int stateVariableCount, FormulaPart[] definitions, FormulaPart result)
    {
        _stateVariableCount = stateVariableCount;
        _definitions = definitions;
        _result = result;
    }

    /// <summary>Reads a formula and checks it completely.</summary>
    /// <exception cref="FormatException">The formula is not correct. The message says why and where.</exception>
    public static Formula Parse(FormulaData data) => new FormulaParser(data).Parse();

    /// <summary>Calculates the result.</summary>
    /// <param name="stateVariables">
    /// Values of the state variables in the order of <see cref="FormulaData.StateVariables"/>.
    /// </param>
    public double Evaluate(ReadOnlySpan<double> stateVariables)
    {
        if (stateVariables.Length != _stateVariableCount)
        {
            throw new ArgumentException(
                $"The formula needs {_stateVariableCount} state variables, not {stateVariables.Length}.");
        }

        double[] variables = new double[_stateVariableCount + _definitions.Length];
        stateVariables.CopyTo(variables);
        var memory = new FormulaMemory(variables);
        for (int i = 0; i < _definitions.Length; i++)
        {
            variables[_stateVariableCount + i] = _definitions[i](memory);
        }

        return _result(memory);
    }
}
