using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.PcSaft;

/// <summary>Reads the parameter files of PC-SAFT.</summary>
internal static class PcSaftReader
{
    public const string ComponentFile = "pcsaft/all_pcsaft_fluids.json";
    public const string PairFile = "pcsaft/mixture_binary_pairs_pcsaft.json";

    /// <summary>In kg/mol.</summary>
    private const double HighestSegmentMass = 1;

    /// <summary>
    /// Molar masses in kg/mol that replace mistyped ones. Each follows from the chemical formula with the atomic masses
    /// C 12.011, H 1.008 and O 15.999 g/mol. The file still has the wrong ones.
    /// </summary>
    private static readonly Dictionary<(string Cas, double Wrong), double> s_correctedMolarMasses = new()
    {
        [("106-97-8", 0.055123)] = 0.058124, // n-butane, C4H10. Its isomer isobutane has 0.058123 in the same file.
        [("592-41-6", 0.084616)] = 0.084162, // 1-hexene, C6H12: two digits are swapped.
        [("111-13-7", 0.12888)] = 0.128215, // 2-octanone, C8H16O
        [("106-68-3", 0.12888)] = 0.128215, // 3-octanone, C8H16O
    };

    public static ImmutableArray<PcSaftComponent> ReadComponents(string json, string source) =>
        [.. DataNode.ParseAll(json, source).Select(ReadComponent)];

    /// <summary>Reads the interactions, each under the CAS numbers of both substances.</summary>
    public static IEnumerable<KeyValuePair<(string, string), PcSaftInteraction>> ReadInteractions(
        string json, string source) =>
        DataNode.ParseAll(json, source).Select(node => KeyValuePair.Create(
            PcSaftLibrary.PairOf(node.Text("CAS1"), node.Text("CAS2")),
            new PcSaftInteraction(node.Number("kij"), node.OptionalNumber("kijT") ?? 0)));

    /// <remarks>
    /// <para>
    /// The limits only detect wrong units and mistyped numbers: a molar mass in g/mol, or a diameter in metres, nanometres or
    /// picometres. Even a hydrogen atom has a diameter of 1.06 angstrom, twice the Bohr radius.
    /// </para>
    /// <para>
    /// A polymer has any molar mass, but that of one segment is still small: 0.13 kg/mol at most in the file of the library.
    /// In g/mol it would be 2 even for hydrogen.
    /// </para>
    /// <para>A zero means that the molecule has no dipoles or no hydrogen bonds, as in the original.</para>
    /// </remarks>
    private static PcSaftComponent ReadComponent(DataNode node)
    {
        string casNumber = node.Text("CAS");
        double segmentNumber = PositiveNumber(node, "m");
        double molarMass = NumberBetween(node, "molemass", 0, segmentNumber * HighestSegmentMass);
        double charge = node.OptionalNumber("charge") ?? 0;
        bool isWater = casNumber == PcSaftComponent.WaterCasNumber;
        return new PcSaftComponent
        {
            Name = node.Text("name"),
            CasNumber = casNumber,
            Aliases = node.Texts("aliases"),
            MolarMass = s_correctedMolarMasses.GetValueOrDefault((casNumber, molarMass), molarMass),
            SegmentNumber = segmentNumber,

            // The diameter of water follows from the temperature, so its file has only a placeholder.
            SegmentDiameter = isWater ? node.Number("sigma") : NumberBetween(node, "sigma", 1, 100),

            // Ions can be described without this attraction, by their size and charge alone.
            DispersionEnergy = charge != 0 && node.Number("u") == 0 ? 0 : PositiveNumber(node, "u"),
            Association = IsMissingOrZero(node, "uAB") ? null : ReadAssociation(node),
            DipoleMoment = IsMissingOrZero(node, "dipm") ? 0 : PositiveNumber(node, "dipm"),
            DipoleNumber = IsMissingOrZero(node, "dipnum") ? 0 : PositiveNumber(node, "dipnum"),
            Charge = charge,
            Reference = node.OptionalText("BibTeX"),
        };
    }

    /// <summary>
    /// A molecule with several groups that bond, for example two hydroxyl groups, has one scheme for each.
    /// </summary>
    private static PcSaftAssociation ReadAssociation(DataNode node)
    {
        try
        {
            string scheme = string.Join('+', node.Texts("assocScheme"));
            return new PcSaftAssociation(PositiveNumber(node, "uAB"), PositiveNumber(node, "volA"), scheme);
        }
        catch (ArgumentException error)
        {
            throw node.Error(error.Message);
        }
    }

    private static bool IsMissingOrZero(DataNode node, string name) => !node.Has(name) || node.Number(name) == 0;

    private static double PositiveNumber(DataNode node, string name) =>
        node.Number(name) is > 0 and var value and < double.PositiveInfinity
            ? value
            : throw node.Error($"\"{name}\" must be positive");

    /// <param name="node">The substance.</param>
    /// <param name="name">Name of the member.</param>
    /// <param name="lowest">The value must be larger.</param>
    /// <param name="highest">The value must not be larger.</param>
    private static double NumberBetween(DataNode node, string name, double lowest, double highest)
    {
        double value = node.Number(name);
        return value > lowest && value <= highest
            ? value
            : throw node.Error($"\"{name}\" must be larger than {lowest} and not larger than {highest}, but is {value}");
    }
}
