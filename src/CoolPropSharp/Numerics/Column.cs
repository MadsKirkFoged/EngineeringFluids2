using System.Numerics;

namespace CoolPropSharp.Numerics;

/// <summary>Arrays that are filled up until vectors divide them without a remainder.</summary>
internal static class Column
{
    /// <summary>Returns one column of a table.</summary>
    /// <param name="rows">The rows of the table.</param>
    /// <param name="value">Takes the number for this column from a row.</param>
    /// <param name="filling">The number for the rows that are added at the end.</param>
    public static double[] Of<T>(IReadOnlyList<T> rows, Func<T, double> value, double filling = 0)
    {
        var column = new double[LengthFor(rows.Count)];
        for (int i = 0; i < column.Length; i++)
        {
            column[i] = i < rows.Count ? value(rows[i]) : filling;
        }

        return column;
    }

    /// <summary>Tells for each vector of a table whether at least one of its rows has a property.</summary>
    public static bool[] VectorsWith<T>(IReadOnlyList<T> rows, Func<T, bool> hasProperty) =>
        [.. rows.Chunk(Vector<double>.Count).Select(vector => vector.Any(hasProperty))];

    /// <summary>The smallest multiple of the size of a vector that is not less than a number of rows.</summary>
    private static int LengthFor(int rows)
    {
        int size = Vector<double>.Count;
        return (rows + size - 1) / size * size;
    }
}
