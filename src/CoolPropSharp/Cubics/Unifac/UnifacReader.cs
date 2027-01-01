using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Cubics;

/// <summary>Reads the three files of <see cref="UnifacLibrary"/>, and reports mistakes in them.</summary>
/// <remarks>
/// The files come from the user. Anything contradictory is an error, because the result would depend on the order of the lines.
/// </remarks>
internal static class UnifacReader
{
    /// <summary>Reads the subgroups, with their numbers as the keys.</summary>
    /// <param name="json">The content of the file.</param>
    /// <param name="source">Name of the file for error messages.</param>
    public static ImmutableDictionary<int, UnifacGroup> ReadGroups(string json, string source)
    {
        var groups = ImmutableDictionary.CreateBuilder<int, UnifacGroup>();
        foreach (DataNode node in DataNode.ParseAll(json, source))
        {
            var group = new UnifacGroup(WholeNumber(node, "sgi"), WholeNumber(node, "mgi"), node.Number("Q_k"));

            // Zero is possible: a carbon atom that is surrounded by four others has no surface.
            if (group.Surface is not (>= 0 and < double.PositiveInfinity))
            {
                throw node.Error($"\"Q_k\" cannot be {group.Surface}");
            }

            AddOnce(groups, group.Number, group, node, $"the subgroup {group.Number}");
        }

        return groups.ToImmutable();
    }

    /// <summary>Reads the effects of main groups on others, with the numbers of both as the key.</summary>
    /// <param name="json">The content of the file.</param>
    /// <param name="source">Name of the file for error messages.</param>
    public static ImmutableDictionary<(int From, int To), UnifacInteraction> ReadInteractions(string json, string source)
    {
        var pairs = ImmutableDictionary.CreateBuilder<(int From, int To), UnifacInteraction>();
        foreach (DataNode node in DataNode.ParseAll(json, source))
        {
            (int i, int j) = (WholeNumber(node, "mgi1"), WholeNumber(node, "mgi2"));
            var effect = new UnifacInteraction(node.Number("a_ij"), node.Number("b_ij"), node.Number("c_ij"));
            var opposite = new UnifacInteraction(node.Number("a_ji"), node.Number("b_ji"), node.Number("c_ji"));
            if (i == j && (effect != UnifacInteraction.None || opposite != UnifacInteraction.None))
            {
                throw node.Error($"the main group {i} cannot have an effect on itself");
            }

            AddOnce(pairs, (i, j), effect, node, $"the effect of main group {i} on {j}");
            AddOnce(pairs, (j, i), opposite, node, $"the effect of main group {j} on {i}");
        }

        return pairs.ToImmutable();
    }

    /// <summary>Reads the fluids and the groups they consist of.</summary>
    /// <param name="json">The content of the file.</param>
    /// <param name="source">Name of the file for error messages.</param>
    /// <param name="groups">All subgroups.</param>
    public static ImmutableArray<UnifacComponent> ReadComponents(
        string json, string source, ImmutableDictionary<int, UnifacGroup> groups) =>
        [.. DataNode.ParseAll(json, source).Select(node => ReadComponent(node, groups))];

    private static UnifacComponent ReadComponent(DataNode node, ImmutableDictionary<int, UnifacGroup> groups)
    {
        var counts = ImmutableSortedDictionary.CreateBuilder<int, int>();
        double surface = 0;
        foreach (DataNode entry in node.Children("groups"))
        {
            (int number, int count) = (WholeNumber(entry, "sgi"), WholeNumber(entry, "count"));
            if (!groups.TryGetValue(number, out UnifacGroup? group))
            {
                throw entry.Error($"there are no data of the subgroup {number}");
            }

            if (count < 0)
            {
                throw entry.Error($"\"count\" cannot be {count}");
            }

            if (!counts.TryAdd(number, count))
            {
                throw entry.Error($"the subgroup {number} is listed twice. Give it once with the total count");
            }

            surface += count * group.Surface;
        }

        if (surface == 0)
        {
            throw node.Error("\"groups\" must contain at least one group with a surface");
        }

        CubicFluid fluid = CubicFluidReader.ReadWithoutIdealGas(node) with
        {
            IdealGas = CubicFluidReader.ReadIdealGas(node),
        };
        return new UnifacComponent(fluid, counts.ToImmutable());
    }

    /// <summary>The same value may occur again, but not another one.</summary>
    private static void AddOnce<TKey, TValue>(
        ImmutableDictionary<TKey, TValue>.Builder values, TKey key, TValue value, DataNode node, string description)
        where TKey : notnull
    {
        if (!values.TryAdd(key, value) && !Equals(values[key], value))
        {
            throw node.Error($"{description} is given twice with different values");
        }
    }

    private static int WholeNumber(DataNode node, string name)
    {
        double value = node.Number(name);
        return value == (int)value
            ? (int)value
            : throw node.Error($"\"{name}\" must be a whole number, but is {value}");
    }
}
