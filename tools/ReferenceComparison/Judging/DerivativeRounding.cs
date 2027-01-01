using System.Text.RegularExpressions;

namespace ReferenceComparison.Judging;

/// <summary>
/// Tells how large the rounding error is in a derivative of second order. It matters where large terms cancel, above
/// all in a very dilute gas.
/// </summary>
/// <remarks>
/// <para>
/// In an ideal gas most of these derivatives are zero or simple, because the terms cancel exactly. A dilute gas differs
/// from it only in proportion to its density, so what is left after cancelling has lost digits. Two estimates describe
/// that:
/// </para>
/// <para>
/// 1. The terms that cancel are as large as the quotient of the properties themselves, A / (B D) for the derivative
/// d(d(A)/d(B)|C)/d(D)|E. Their last digits remain as an error. In an ideal gas, energy and enthalpy depend on
/// temperature only. Where two of these three describe a change, it is divided by a difference that is proportional to
/// the reduced density, and so is the error.
/// </para>
/// <para>
/// 2. Where the result is caused by the deviation from the ideal gas, its relative error is that of the terms divided
/// by the reduced density. In the original the second density derivative of alphar has the same error, see 02-7.5 in
/// docs/DIFFERENCES.md.
/// </para>
/// </remarks>
internal static partial class DerivativeRounding
{
    /// <summary>
    /// Relative error of the terms. Each contains derivatives of the equation of state, which are sums of up to 60
    /// terms that partly cancel themselves. So this is more than the last digit of a double.
    /// </summary>
    private const double Rounding = 1e-13;

    /// <summary>Returns the largest difference that rounding explains, or 0 for other outputs.</summary>
    /// <param name="question">The question whose answers differ.</param>
    /// <param name="value">The answer to it.</param>
    /// <param name="valueOf">Returns another property at the same state.</param>
    public static double ErrorOf(Question question, double value, Func<string, double> valueOf)
    {
        Match match = SecondOrder().Match(question.Output);
        if (!match.Success)
        {
            return 0;
        }

        double reducedDensity = valueOf("Dmolar") / valueOf("rhomolar_critical");
        double SizeOf(string property) => Math.Abs(property switch
        {
            "Hmolar" or "Umolar" or "Gmolar" => valueOf("gas_constant") * valueOf("T"),
            "Hmass" or "Umass" or "Gmass" => valueOf("gas_constant") * valueOf("T") / valueOf("molar_mass"),
            "Smolar" or "Cpmolar" or "Cvmolar" => valueOf("gas_constant"),
            "Smass" or "Cpmass" or "Cvmass" => valueOf("gas_constant") / valueOf("molar_mass"),
            _ => valueOf(property),
        });

        double sizeOfTerms = SizeOf(match.Groups["of"].Value);
        CaptureCollection withRespectTo = match.Groups["to"].Captures;
        CaptureCollection heldConstant = match.Groups["at"].Captures;
        for (int i = 0; i < withRespectTo.Count; i++)
        {
            bool isNearlySame = DependsOnTemperature(withRespectTo[i].Value)
                && DependsOnTemperature(heldConstant[i].Value);
            sizeOfTerms /= SizeOf(withRespectTo[i].Value) * (isNearlySame ? Math.Min(reducedDensity, 1) : 1);
        }

        return Rounding * Math.Max(sizeOfTerms, Math.Abs(value) / reducedDensity);
    }

    /// <summary>Whether a property of an ideal gas depends on temperature only.</summary>
    private static bool DependsOnTemperature(string property) =>
        property is "T" or "Tau" or "Hmolar" or "Hmass" or "Umolar" or "Umass";

    /// <summary>
    /// Derivatives of second order. Heat capacities and the speed of sound contain second derivatives themselves, so
    /// their first derivatives belong to this group, too.
    /// </summary>
    [GeneratedRegex(@"^d\(d\((?<of>\w+)\)/d\((?<to>\w+)\)\|(?<at>\w+)\)/d\((?<to>\w+)\)\|(?<at>\w+)$|"
        + @"^d\((?<of>C[pv]\w+|speed_of_sound)\)/d\((?<to>\w+)\)\|(?<at>(?!sigma)\w+)$")]
    private static partial Regex SecondOrder();
}
