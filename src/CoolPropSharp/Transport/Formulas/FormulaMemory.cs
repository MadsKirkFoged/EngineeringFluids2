namespace CoolPropSharp.Transport.Formulas;

/// <summary>The values a formula works with while it is evaluated.</summary>
/// <param name="variables">
/// Values of the state variables, followed by room for the names that the formula defines with "let".
/// </param>
internal sealed class FormulaMemory(double[] variables)
{
    public double[] Variables => variables;

    /// <summary>The current index of a sum, counted from 0.</summary>
    public int Index { get; set; }
}

/// <summary>A part of a formula, ready to be evaluated.</summary>
internal delegate double FormulaPart(FormulaMemory memory);
