namespace CoolPropSharp.Api;

/// <summary>
/// Reads output names: a property such as "Dmass", a value of a fuel gas such as "HHVmolar", or a derivative in one of three forms.
/// </summary>
/// <remarks>
/// <list type="table">
/// <item><term>d(A)/d(B)|C</term><description>partial derivative at constant C</description></item>
/// <item><term>d(A)/d(B)|sigma</term><description>derivative along the saturation curve</description></item>
/// <item><term>d(d(A)/d(B)|C)/d(D)|E</term><description>second partial derivative</description></item>
/// </list>
/// The letter before a parenthesis is not checked, so "∂(P)/∂(T)|D" works as well.
/// </remarks>
internal static class RequestedOutputParser
{
    private const char FractionBar = '/';
    private const char ConditionBar = '|';
    private const string SaturationCurve = "sigma";

    /// <exception cref="UnknownPropertyException">The text is neither a property nor a derivative.</exception>
    public static RequestedOutput Parse(string text) =>
        TryParseProperty(text)
        ?? FuelGasOutputs.Find(text)
        ?? TryParseFirstDerivative(text)
        ?? TryParseSecondDerivative(text)
        ?? throw new UnknownPropertyException(
            $"'{text}' is neither the name of a property nor a derivative such as 'd(Hmass)/d(T)|P'. "
            + $"Names are case sensitive.");

    private static RequestedOutput? TryParseProperty(string text) =>
        PropertyCatalogue.TryFind(text, out Property property) ? new PropertyOutput(property) : null;

    private static RequestedOutput? TryParseFirstDerivative(string text)
    {
        bool isNested = text.AsSpan().Count(ConditionBar) > 1 || text.AsSpan().Count(FractionBar) > 1;
        if (isNested
            || SplitDerivative(text) is not var (numerator, denominator, condition)
            || !PropertyCatalogue.TryFind(numerator, out Property of)
            || !PropertyCatalogue.TryFind(denominator, out Property withRespectTo))
        {
            return null;
        }

        if (condition.Equals(SaturationCurve, StringComparison.OrdinalIgnoreCase))
        {
            return new SaturationDerivativeOutput(of, withRespectTo);
        }

        return PropertyCatalogue.TryFind(condition, out Property heldConstant)
            ? new PartialDerivativeOutput(of, withRespectTo, heldConstant)
            : null;
    }

    private static RequestedOutput? TryParseSecondDerivative(string text)
    {
        if (SplitDerivative(text) is not var (numerator, denominator, condition)
            || TryParseFirstDerivative(numerator) is not PartialDerivativeOutput first
            || !PropertyCatalogue.TryFind(denominator, out Property withRespectTo)
            || !PropertyCatalogue.TryFind(condition, out Property heldConstant))
        {
            return null;
        }

        return new SecondPartialDerivativeOutput(first, withRespectTo, heldConstant);
    }

    /// <summary>
    /// Splits "d(A)/d(B)|C" into A, B and C. The last bars count, because A may be a derivative itself.
    /// </summary>
    private static (string Numerator, string Denominator, string Condition)? SplitDerivative(string text)
    {
        int conditionBar = text.LastIndexOf(ConditionBar);
        int fractionBar = conditionBar < 0 ? -1 : text.LastIndexOf(FractionBar, conditionBar);
        if (fractionBar < 0)
        {
            return null;
        }

        string? numerator = InsideParentheses(text[..fractionBar]);
        string? denominator = InsideParentheses(text[(fractionBar + 1)..conditionBar]);
        return numerator is null || denominator is null
            ? null
            : (numerator, denominator, text[(conditionBar + 1)..]);
    }

    /// <summary>Returns the text between the outermost parentheses of "d(...)".</summary>
    private static string? InsideParentheses(string text)
    {
        int open = text.IndexOf('(');
        int close = text.LastIndexOf(')');
        return open > 0 && close > open ? text[(open + 1)..close] : null;
    }
}
