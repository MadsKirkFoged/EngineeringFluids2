namespace CoolPropSharp.Cubics;

/// <summary>The binary interaction parameters k_ij of all pairs of components. They are 0 unless something else is known.</summary>
internal sealed class InteractionMatrix
{
    private readonly double[,] _values;

    public InteractionMatrix(int componentCount)
        : this(new double[componentCount, componentCount])
    {
    }

    private InteractionMatrix(double[,] values) => _values = values;

    /// <summary>k_ij, which is equal to k_ji. A component does not interact with itself in a special way.</summary>
    public double this[int i, int j] => _values[i, j];

    /// <summary>The same parameters except for one pair.</summary>
    public InteractionMatrix With(int i, int j, double value)
    {
        var values = (double[,])_values.Clone();
        values[i, j] = values[j, i] = value;
        return new InteractionMatrix(values);
    }

    /// <summary>The parameters of some of the components only.</summary>
    public InteractionMatrix Among(IReadOnlyList<int> chosen)
    {
        var values = new double[chosen.Count, chosen.Count];
        for (int i = 0; i < chosen.Count; i++)
        {
            for (int j = 0; j < chosen.Count; j++)
            {
                values[i, j] = _values[chosen[i], chosen[j]];
            }
        }

        return new InteractionMatrix(values);
    }
}
