using System.Collections.Frozen;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CoolPropSharp.Combustion;

/// <summary>How many atoms of each element a molecule has, for example "C_{2}H_{6}O_{1}" or "C4H8O".</summary>
internal sealed partial class ChemicalFormula
{
    private readonly string _text;
    private readonly FrozenDictionary<string, int> _atoms;

    private ChemicalFormula(string text, FrozenDictionary<string, int> atoms)
    {
        _text = text;
        _atoms = atoms;
    }

    /// <summary>The symbols of all elements in the molecule.</summary>
    public IEnumerable<string> Elements => _atoms.Keys;

    /// <summary>The number of atoms of an element, or 0.</summary>
    /// <param name="element">Its symbol, for example "C".</param>
    public int this[string element] => _atoms.GetValueOrDefault(element);

    /// <summary>Reads a formula. Returns null for "N/A".</summary>
    /// <param name="text">
    /// A formula in which each number stands behind its element. Structures such as "CHF=CHF (trans)" can be read as well.
    /// </param>
    public static ChemicalFormula? Parse(string text)
    {
        if (text == "N/A")
        {
            return null;
        }

        var atoms = new Dictionary<string, int>();
        foreach (Match match in ElementWithNumber().Matches(text))
        {
            string number = match.Groups["number"].Value;
            string element = match.Groups["element"].Value;
            atoms[element] = atoms.GetValueOrDefault(element)
                + (number.Length > 0 ? int.Parse(number, CultureInfo.InvariantCulture) : 1);
        }

        return new ChemicalFormula(text, atoms.ToFrozenDictionary());
    }

    /// <inheritdoc/>
    public override string ToString() => _text;

    [GeneratedRegex(@"(?<element>[A-Z][a-z]?)(_\{)?(?<number>\d*)")]
    private static partial Regex ElementWithNumber();
}
