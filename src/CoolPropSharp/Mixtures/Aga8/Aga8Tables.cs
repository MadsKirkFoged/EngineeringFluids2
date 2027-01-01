using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Mixtures.Gerg;

namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>
/// The published numbers of the DETAIL equation, with the units of the publication. They are read from
/// <c>data/aga8/detail.json</c>.
/// </summary>
/// <remarks>The components and their names are the same 21 as in GERG-2008, in the order of AGA 8.</remarks>
internal sealed class Aga8Tables
{
    private static readonly Lazy<Aga8Tables> s_published = new(
        () => new Aga8Tables(DataArchive.ReadText("aga8/detail.json")));

    private readonly Dictionary<(string, string), DetailPair> _pairs;

    /// <param name="json">A text with the structure of <c>data/aga8/detail.json</c>.</param>
    public Aga8Tables(string json)
    {
        DataNode file = DataNode.ParseAll(json, "aga8/detail.json").Single();
        GasConstant = file.Number("gas_constant");
        Terms = [.. file.Children("terms").Select(ReadTerm)];
        Dictionary<string, DataNode> idealGases = file.Children("ideal_gas").ToDictionary(node => node.Text("name"));
        Components = [.. file.Children("components").Select(
            node => ReadComponent(node, idealGases[node.Text("name")]))];
        Names = [.. Components.Select(component => component.Name)];
        _pairs = file.Children("pairs").ToDictionary(
            node => (node.Text("first"), node.Text("second")), ReadPair);
    }

    public static Aga8Tables Published => s_published.Value;

    /// <summary>R in J/(mol·K).</summary>
    public double GasConstant { get; }

    /// <summary>The 58 terms in the order of the publication.</summary>
    public ImmutableArray<DetailTerm> Terms { get; }

    public ImmutableArray<DetailComponent> Components { get; }

    /// <summary>The names of the components in the order of the publication.</summary>
    public ImmutableArray<string> Names { get; }

    /// <summary>Finds the components of a mixture.</summary>
    /// <param name="names">Names as for <see cref="Find"/>.</param>
    /// <exception cref="UnknownFluidException">
    /// A fluid does not exist, it is not a component, or it is named twice.
    /// </exception>
    public ImmutableArray<DetailComponent> FindAll(IReadOnlyList<string> names)
    {
        ImmutableArray<DetailComponent> components = [.. names.Select(Find)];
        return components.GroupBy(component => component.Name).FirstOrDefault(group => group.Count() > 1) is { } twice
            ? throw new UnknownFluidException(
                $"{twice.Key} is in the mixture twice. Name it once, with the sum of both fractions.")
            : components;
    }

    /// <summary>Finds a component.</summary>
    /// <param name="name">A name in <see cref="Names"/>, or any name of the same fluid in the general library.</param>
    /// <exception cref="UnknownFluidException">The fluid does not exist, or it is not a component.</exception>
    public DetailComponent Find(string name)
    {
        int index = Names.IndexOf(name);
        if (index < 0)
        {
            string casNumber = FluidLibrary.Shipped.Find(name).Identity.CasNumber;
            index = Names.IndexOf(GergTables.Of(GergEdition.Gerg2008).NameOf(casNumber) ?? name);
        }

        return index >= 0
            ? Components[index]
            : throw new UnknownFluidException(
                $"'{name}' is not a component of the AGA 8 equations. The components are {string.Join(", ", Names)}.");
    }

    /// <summary>The parameters of two components in any order. A pair that is not listed has only ones.</summary>
    public DetailPair PairOf(string first, string second) =>
        _pairs.GetValueOrDefault((first, second)) ?? _pairs.GetValueOrDefault((second, first)) ?? DetailPair.Ideal;

    private static DetailTerm ReadTerm(DataNode node) => new(
        node.Number("a"),
        (int)node.Number("b"),
        (int)node.Number("k"),
        node.Number("u"),
        node.OptionalText("factor") switch
        {
            null => DetailFactor.None,
            "G" => DetailFactor.Orientation,
            "Q" => DetailFactor.Quadrupole,
            "F" => DetailFactor.HighTemperature,
            "S" => DetailFactor.Dipole,
            "W" => DetailFactor.Association,
            _ => throw node.Error($"there is no factor \"{node.Text("factor")}\""),
        });

    private static DetailComponent ReadComponent(DataNode node, DataNode idealGas) => new(
        node.Text("name"),
        node.Number("M") / 1000,
        node.Number("E"),
        node.Number("K"),
        node.Number("G"),
        node.OptionalNumber("Q") ?? 0,
        node.OptionalNumber("F") ?? 0,
        node.OptionalNumber("S") ?? 0,
        node.OptionalNumber("W") ?? 0,
        idealGas.Numbers("n"),
        idealGas.Numbers("theta"));

    private static DetailPair ReadPair(DataNode node) => new(
        node.OptionalNumber("E") ?? 1,
        node.OptionalNumber("U") ?? 1,
        node.OptionalNumber("K") ?? 1,
        node.OptionalNumber("G") ?? 1);
}

/// <summary>What a term of the DETAIL equation is multiplied by, besides powers of density and temperature.</summary>
internal enum DetailFactor
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>G, for molecules that are not round.</summary>
    Orientation,

    /// <summary>Q, the quadrupole moment.</summary>
    Quadrupole,

    /// <summary>F, which only hydrogen has.</summary>
    HighTemperature,

    /// <summary>S, the dipole moment. Only for the second virial coefficient.</summary>
    Dipole,

    /// <summary>W, which only water has. Only for the second virial coefficient.</summary>
    Association,
}

/// <summary>A term a·delta^b·(U/T)^u·exp(-delta^k). Without an exponential, k is zero.</summary>
/// <param name="A">The coefficient a.</param>
/// <param name="B">The exponent b of the density.</param>
/// <param name="K">The exponent k in the exponential.</param>
/// <param name="U">The exponent u of the temperature.</param>
/// <param name="Factor">The factor of the composition.</param>
internal sealed record DetailTerm(double A, int B, int K, double U, DetailFactor Factor);

/// <summary>A component of the DETAIL equation.</summary>
/// <param name="Name">The name, for example "methane".</param>
/// <param name="MolarMass">In kg/mol.</param>
/// <param name="Energy">E in K.</param>
/// <param name="Size">K in (L/mol)^(1/3).</param>
/// <param name="Orientation">G.</param>
/// <param name="Quadrupole">Q.</param>
/// <param name="HighTemperature">F.</param>
/// <param name="Dipole">S.</param>
/// <param name="Association">W.</param>
/// <param name="IdealGasCoefficients">n1 to n7 of the ideal gas, n2 in K.</param>
/// <param name="IdealGasTemperatures">theta4 to theta7 of the ideal gas in K.</param>
internal sealed record DetailComponent(
    string Name,
    double MolarMass,
    double Energy,
    double Size,
    double Orientation,
    double Quadrupole,
    double HighTemperature,
    double Dipole,
    double Association,
    ImmutableArray<double> IdealGasCoefficients,
    ImmutableArray<double> IdealGasTemperatures)
{
    /// <summary>The change of enthalpy and entropy per mole for another reference state.</summary>
    public CaloricShift CaloricShift { get; init; }
}

/// <summary>By what the averages of two components are multiplied when their molecules meet.</summary>
/// <param name="VirialEnergy">E_ij, for the second virial coefficient.</param>
/// <param name="Energy">U_ij, for the mixture energy.</param>
/// <param name="Size">K_ij.</param>
/// <param name="Orientation">G_ij.</param>
internal sealed record DetailPair(double VirialEnergy, double Energy, double Size, double Orientation)
{
    /// <summary>Two components without parameters.</summary>
    public static DetailPair Ideal { get; } = new(1, 1, 1, 1);
}
