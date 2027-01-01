using System.Collections.Immutable;
using CoolPropSharp.Cubics;

namespace CoolPropSharp;

/// <summary>
/// The parameters of the UNIFAC method, which describes a molecule by the groups of atoms it consists of. The equation VTPR
/// calculates mixtures with it.
/// </summary>
/// <remarks>
/// <para>
/// The parameters for VTPR are sold by their authors, so neither this library nor CoolProp contains them. They are read from
/// three files that the user provides, in the format of CoolProp.
/// </para>
/// <para>A library never changes. The methods <c>With...</c> return a new one.</para>
/// </remarks>
public sealed class UnifacLibrary
{
    private const string GroupFile = "group_data.json";
    private const string InteractionFile = "interaction_parameters.json";
    private const string ComponentFile = "decompositions.json";

    private readonly ImmutableDictionary<int, UnifacGroup> _groups;
    private readonly ImmutableDictionary<(int From, int To), UnifacInteraction> _interactions;
    private readonly ImmutableArray<UnifacComponent> _components;

    private UnifacLibrary(
        ImmutableDictionary<int, UnifacGroup> groups,
        ImmutableDictionary<(int From, int To), UnifacInteraction> interactions,
        ImmutableArray<UnifacComponent> components)
    {
        _groups = groups;
        _interactions = interactions;
        _components = components;
    }

    /// <summary>The fluids whose groups are known.</summary>
    public IReadOnlyList<UnifacComponent> Components => _components;

    /// <summary>
    /// Reads the files <c>group_data.json</c>, <c>interaction_parameters.json</c> and <c>decompositions.json</c>.
    /// </summary>
    /// <param name="folder">The folder that contains them.</param>
    /// <exception cref="IOException">A file cannot be read.</exception>
    /// <exception cref="InvalidFluidDataException">The content of a file is not as expected.</exception>
    public static UnifacLibrary Load(string folder)
    {
        string Read(string file) => File.ReadAllText(Path.Combine(folder, file));
        return Parse(Read(GroupFile), Read(InteractionFile), Read(ComponentFile));
    }

    /// <summary>Reads the parameters from the contents of the three files.</summary>
    /// <param name="groups">
    /// A list of subgroups with their number (sgi), that of their main group (mgi) and their surface (Q_k).
    /// </param>
    /// <param name="interactions">
    /// A list of pairs of main groups (mgi1, mgi2) with a_ij, b_ij, c_ij for the effect of the first on the second, and a_ji,
    /// b_ji, c_ji for the opposite.
    /// </param>
    /// <param name="components">
    /// A list of fluids with name, Tc, pc, acentric, molemass, and groups with count and sgi. An alpha function (alpha) and the
    /// ideal gas (alpha0) are optional.
    /// </param>
    /// <exception cref="InvalidFluidDataException">Something is missing, impossible or contradictory.</exception>
    public static UnifacLibrary Parse(string groups, string interactions, string components)
    {
        ImmutableDictionary<int, UnifacGroup> groupOfNumber = UnifacReader.ReadGroups(groups, GroupFile);
        return new UnifacLibrary(
            groupOfNumber,
            UnifacReader.ReadInteractions(interactions, InteractionFile),
            UnifacReader.ReadComponents(components, ComponentFile, groupOfNumber));
    }

    /// <summary>Finds a fluid by its exact name.</summary>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    public UnifacComponent Find(string name) =>
        _components.FirstOrDefault(component => component.Fluid.Name == name)
        ?? throw new UnknownFluidException(
            $"The UNIFAC library does not know the groups of '{name}'. It has {_components.Length} fluids, and their names "
            + $"must be written exactly as in the file.");

    /// <summary>The effect of one main group on another.</summary>
    /// <exception cref="InvalidFluidDataException">It is not known.</exception>
    public UnifacInteraction InteractionBetween(int mainGroup, int otherMainGroup) =>
        mainGroup == otherMainGroup
            ? UnifacInteraction.None
            : _interactions.TryGetValue((mainGroup, otherMainGroup), out UnifacInteraction? interaction)
                ? interaction
                : throw new InvalidFluidDataException(
                    $"The UNIFAC library has no parameters for the main groups {mainGroup} and {otherMainGroup}.");

    /// <summary>Returns a library with another effect of one main group on another. The opposite effect stays the same.</summary>
    /// <exception cref="ArgumentException">
    /// Both main groups are the same. A group has no effect on itself in this method.
    /// </exception>
    public UnifacLibrary WithInteraction(int mainGroup, int otherMainGroup, UnifacInteraction interaction) =>
        mainGroup != otherMainGroup
            ? new(_groups, _interactions.SetItem((mainGroup, otherMainGroup), interaction), _components)
            : throw new ArgumentException(
                $"The main group {mainGroup} has no effect on itself, so it cannot be changed.", nameof(otherMainGroup));

    /// <summary>Returns a library in which one subgroup has another surface Q_k.</summary>
    /// <exception cref="InvalidFluidDataException">There is no such subgroup.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The surface is negative or not finite.</exception>
    public UnifacLibrary WithSurface(int subgroup, double surface) => surface is >= 0 and < double.PositiveInfinity
        ? new(_groups.SetItem(subgroup, Group(subgroup) with { Surface = surface }), _interactions, _components)
        : throw new ArgumentOutOfRangeException(
            nameof(surface), InvariantText.Of($"The surface of a group cannot be {surface}."));

    /// <summary>A subgroup.</summary>
    /// <exception cref="InvalidFluidDataException">There is no such subgroup.</exception>
    internal UnifacGroup Group(int number) => _groups.TryGetValue(number, out UnifacGroup? group)
        ? group
        : throw new InvalidFluidDataException($"The UNIFAC library has no subgroup with the number {number}.");
}

/// <summary>A fluid together with the groups its molecule consists of.</summary>
/// <param name="Fluid">The constants of the fluid.</param>
/// <param name="GroupCounts">How many times the molecule contains a subgroup, with its number as the key.</param>
public sealed record UnifacComponent(CubicFluid Fluid, IReadOnlyDictionary<int, int> GroupCounts);

/// <summary>
/// The effect of one main group on another: exp(-(A/T + B + C·T)), where T is the temperature in K.
/// </summary>
/// <param name="A">In K.</param>
/// <param name="B">Without unit.</param>
/// <param name="C">In 1/K.</param>
public sealed record UnifacInteraction(double A, double B = 0, double C = 0)
{
    /// <summary>That of a group on itself.</summary>
    internal static UnifacInteraction None { get; } = new(0);
}

/// <summary>A kind of group.</summary>
/// <param name="Number">Number of the subgroup.</param>
/// <param name="MainGroup">Number of the main group. All its subgroups interact in the same way.</param>
/// <param name="Surface">The surface parameter Q_k.</param>
internal sealed record UnifacGroup(int Number, int MainGroup, double Surface);
