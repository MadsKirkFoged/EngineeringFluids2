using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Judging;

/// <summary>Recognises differences between cubic equations that come from the last digits of a calculation.</summary>
internal static class CubicRounding
{
    /// <summary>Whether neither library is wrong, because rounding alone can cause the difference.</summary>
    public static bool Explains(Finding finding, ILibrary original, ILibrary ours, FluidUnderTest fluid) =>
        IsRoundingOfThinGas(finding, fluid)
        || IsLostInEnergy(finding, original, ours, fluid)
        || IsCompressibilityOfTables(finding, original)
        || IsQuotientOfRounding(finding, original)
        || IsAtCriticalTemperature(finding, original, ours, fluid);

    /// <summary>
    /// The derivative of alphar by tau contains the attraction a/(R·b·(Delta1 - Delta2)) times the difference of two logarithms
    /// ln(1 + x). In a thin gas x is tiny, and the original loses its digits when it adds 1. This error of 2.2e-16 is
    /// multiplied by a/(R·b·(Delta1 - Delta2)). This is 2.1 times the critical temperature for PR and 4.9 times for SRK, and up
    /// to four times as much for a cold fluid with PR, or twice as much with SRK.
    /// </summary>
    private static bool IsRoundingOfThinGas(Finding finding, FluidUnderTest fluid)
    {
        const double LargestError = 2.2e-16 * 9; // Per K of the critical temperature.
        return finding.Case.Question.Output == "dalphar_dtau_constdelta"
            && finding.Original.ValueOrNull - finding.Ours.ValueOrNull is { } difference
            && Math.Abs(difference) <= LargestError * fluid.CriticalTemperature;
    }

    /// <summary>
    /// Some derivatives are quotients of two numbers that are zero except for rounding. If the original finds exactly zero, it
    /// refuses. Then its answers for nearly the same temperature must scatter by as much as half our value.
    /// </summary>
    private static bool IsQuotientOfRounding(Finding finding, ILibrary original)
    {
        Question question = finding.Case.Question;
        Inputs inputs = question.Inputs;
        if (!question.Output.StartsWith("d(", StringComparison.Ordinal) || finding.Original.IsValue || !finding.Ours.IsValue
            || !inputs.Are("T", "P"))
        {
            return false;
        }

        const double SmallStep = 1e-14;
        double[] nearby =
        [
            .. Enumerable.Range(-10, 21)
                .Select(i => new Inputs("T", inputs.ValueOf("T") * (1 + i * SmallStep), "P", inputs.ValueOf("P")))
                .Select(near => original.Ask(question.At(near)))
                .Where(answer => answer.IsValue)
                .Select(answer => answer.Value),
        ];
        return nearby.Length > 1 && nearby.Max() - nearby.Min() >= Math.Abs(finding.Ours.Value) / 2;
    }

    /// <summary>
    /// Pressure and density of a saturated phase come from two tables, which agree to about ten digits next to the critical
    /// point. The original does not calculate Z from the pressure that it returns, but from the one that belongs to the
    /// density. Our value must be p / (rho·R·T) with the numbers of the original.
    /// </summary>
    private static bool IsCompressibilityOfTables(Finding finding, ILibrary original)
    {
        const double SameValue = 1e-12;
        const double DigitsOfTables = 1e-9;
        Question question = finding.Case.Question;
        double? ValueOf(string output) => original.Ask(question.For(output)).ValueOrNull;
        if (question.Output != "Z" || ValueOf("Q") is not (0 or 1))
        {
            return false;
        }

        double? expected = ValueOf("P") / (ValueOf("Dmolar") * ValueOf("gas_constant") * ValueOf("T"));
        return Math.Abs(finding.Ours.ValueOrNull / expected - 1 ?? double.NaN) <= SameValue
            && Math.Abs(finding.Original.ValueOrNull / expected - 1 ?? double.NaN) <= DigitsOfTables;
    }

    /// <summary>Whether the phases differ only because one library finds a temperature just above the critical one.</summary>
    private static bool IsAtCriticalTemperature(Finding finding, ILibrary original, ILibrary ours, FluidUnderTest fluid)
    {
        const double SameTemperature = 1e-8;
        Question temperature = finding.Case.Question.For("T");
        return finding.Case.Question.Output == "Phase"
            && original.Ask(temperature).ValueOrNull / fluid.CriticalTemperature - 1 is { } first
            && ours.Ask(temperature).ValueOrNull / fluid.CriticalTemperature - 1 is { } second
            && first * second <= 0
            && Math.Abs(first - second) <= SameTemperature;
    }

    /// <summary>
    /// In a very thin gas the internal energy hardly depends on the density, so 13 digits of the energy leave only a few of the
    /// density. The original must confirm that our state has the energy with this precision, and it must give our answer there.
    /// </summary>
    private static bool IsLostInEnergy(Finding finding, ILibrary original, ILibrary ours, FluidUnderTest fluid)
    {
        const double DigitsOfEnergy = 1e-13;
        const double SameValue = 1e-9;
        Question question = finding.Case.Question;
        Inputs inputs = question.Inputs;
        if (!inputs.Has("T") || !inputs.Has("Umolar") || !finding.Ours.IsValue
            || ours.Ask(question.For("Dmolar")).ValueOrNull is not { } density)
        {
            return false;
        }

        Question atOurState = question.At(new Inputs("T", inputs.ValueOf("T"), "Dmolar", density));
        double energy = inputs.ValueOf("Umolar");
        double size = Math.Max(Math.Abs(energy), fluid.GasConstant * fluid.CriticalTemperature);
        return Math.Abs(original.Ask(atOurState.For("Umolar")).ValueOrNull - energy ?? double.NaN) <= DigitsOfEnergy * size
            && Math.Abs(original.Ask(atOurState).ValueOrNull / finding.Ours.Value - 1 ?? double.NaN) <= SameValue;
    }
}
