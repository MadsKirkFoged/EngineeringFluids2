namespace ReferenceComparison.Libraries;

/// <summary>
/// The original, asked with inputs that are off by one or two units in the last digit. The differences it shows are
/// the rounding noise of the original itself, so no tolerance can sensibly be tighter than that.
/// </summary>
internal sealed class NudgedLibrary(ILibrary original) : ILibrary
{
    public Answer Ask(Question question)
    {
        Inputs inputs = question.Inputs;
        return original.Ask(question.At(inputs with
        {
            Value1 = IsQuality(inputs.Name1) ? inputs.Value1 : Rounding.Shift(inputs.Value1, 2),
            Value2 = IsQuality(inputs.Name2) ? inputs.Value2 : Rounding.Shift(inputs.Value2, -1),
        }));
    }

    /// <summary>
    /// A quality or relative humidity of exactly 0 or 1 has a meaning of its own and must stay exact.
    /// </summary>
    private static bool IsQuality(string name) => name is "Q" or "Qmass" or "R";
}
