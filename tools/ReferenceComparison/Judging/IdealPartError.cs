using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// The error of the original in the energies of multi-fluid mixtures. The GERG equations and the cubic ones do not have it.
/// </summary>
internal sealed class IdealPartError(ILibrary original, ILibrary ours)
{
    public static readonly KnownDefect Defect = new(
        "08-5", "The ideal part of a component uses its critical instead of its reducing constants");

    /// <summary>
    /// Adds the error to a value of our library. It depends on temperature and composition, but neither on the density nor on
    /// the number of phases, because the density enters as a logarithm.
    /// </summary>
    /// <param name="value">The right value.</param>
    /// <param name="property">The name of the property. Only energies and entropy change.</param>
    /// <param name="fluid">The name of the mixture.</param>
    /// <param name="state">The state with this value.</param>
    public double AddTo(double value, string property, string fluid, StateOfMixture state)
    {
        if (!IsEnergy(property) || !fluid.StartsWith("HEOS::", StringComparison.Ordinal))
        {
            return value;
        }

        var condition = new Inputs("T", state.Temperature, "Dmolar", state.Density);
        return new MixtureJudge(original, ours).ValueWithWrongIdealPart(new Question(fluid, property, condition), value)
            ?? value;
    }

    /// <summary>Whether a property is an energy or the entropy.</summary>
    public static bool IsEnergy(string property) => property is "Hmolar" or "Smolar" or "Umolar";
}
