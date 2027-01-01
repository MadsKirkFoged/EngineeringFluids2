using System.Runtime.InteropServices;

namespace CoolPropSharp.Tables.Grids;

/// <summary>Keeps the grids of a fluid in a folder. <see cref="TableFile"/> describes the files.</summary>
/// <param name="folder">The folder.</param>
/// <param name="source">The fluid.</param>
/// <exception cref="InvalidTableOptionsException">The folder cannot be used.</exception>
internal sealed class GridStore(string folder, FluidModel source)
{
    private readonly string _folder = TableFile.OpenFolder(folder);

    /// <summary>Fills an empty table from its file, or calculates it when there is no usable file.</summary>
    public void Fill(UniformTable table)
    {
        var file = new TableFile(_folder, $"{source.Name}-{table.Variable}", GridFingerprint.Of(table, source));
        file.ReadOrCalculate(
            NumberCountOf(table),
            numbers => CopyTo(table, numbers),
            () =>
            {
                UniformTableBuilder.Fill(table, source);
                return table;
            },
            NumbersOf);
    }

    // ---- The numbers of a table, always in the same order. ----

    private static int NumberCountOf(UniformTable table)
    {
        int count = 0;
        ForEachBlock(table, block => count += block.Length);
        return count;
    }

    private static List<double> NumbersOf(UniformTable table)
    {
        var numbers = new List<double>(NumberCountOf(table));
        ForEachBlock(table, block => numbers.AddRange(block));
        return numbers;
    }

    private static UniformTable CopyTo(UniformTable table, double[] numbers)
    {
        int position = 0;
        ForEachBlock(table, block =>
        {
            numbers.AsSpan(position, block.Length).CopyTo(block);
            position += block.Length;
        });
        return table;
    }

    private static void ForEachBlock(UniformTable table, Action<Span<double>> action)
    {
        foreach (Property property in UniformTable.StoredProperties(table.Variable))
        {
            action(MemoryMarshal.Cast<NodeValues, double>(table.AllValuesOf(property).AsSpan()));
        }

        foreach (Property property in UniformTable.TransportProperties)
        {
            action(table.AllTransportOf(property));
        }
    }
}
