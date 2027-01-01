using CoolPropSharp;

namespace ReferenceComparison.Judging;

/// <summary>The four molar masses of PC-SAFT that are mistyped in the data file of the original, see 09-P4.</summary>
internal static class MistypedMasses
{
    private static readonly Dictionary<string, (int Carbon, int Hydrogen, int Oxygen)> s_formulas = new()
    {
        ["N-BUTANE"] = (4, 10, 0),
        ["1-HEXENE"] = (6, 12, 0),
        ["2-OCTANONE"] = (8, 16, 1),
        ["3-OCTANONE"] = (8, 16, 1),
    };

    /// <summary>Whether there is such a substance, and our library has the molar mass of its formula.</summary>
    public static bool AreCorrected(PcSaftComponent[] components)
    {
        PcSaftComponent[] mistyped = [.. components.Where(component => s_formulas.ContainsKey(component.Name))];
        return mistyped.Length > 0 && mistyped.All(HasMassOfFormula);
    }

    private static bool HasMassOfFormula(PcSaftComponent component)
    {
        const double Accuracy = 1e-5; // Tables of atomic masses differ in the sixth digit.
        (int carbon, int hydrogen, int oxygen) = s_formulas[component.Name];
        double expected = (12.011 * carbon + 1.008 * hydrogen + 15.999 * oxygen) * 1e-3;
        return Math.Abs(component.MolarMass / expected - 1) < Accuracy;
    }
}
