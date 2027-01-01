namespace CoolPropSharp.Mixtures;

/// <summary>
/// The temperature and molar volume that make a mixture comparable with its components: tau = Temperature / T and
/// delta = rho · Volume.
/// </summary>
/// <remarks>
/// The derivatives follow the convention that is explained in <see cref="IMixtureEquation"/>. The volume is used and not
/// the density, because the mixing rules are written for it and all formulas become shorter.
/// </remarks>
/// <param name="Temperature">T_r in K and its derivatives with respect to mole fractions.</param>
/// <param name="Volume">v_r in m³/mol and its derivatives with respect to mole fractions.</param>
internal sealed record ReducingState(CompositionFunction Temperature, CompositionFunction Volume)
{
    /// <summary>rho_r in mol/m³.</summary>
    public double Density => 1 / Volume.Value;

    /// <summary>
    /// A reducing state that is the same for every composition. Cubic equations use 1 K and 1 mol/m³.
    /// </summary>
    public static ReducingState Constant(double temperature, double density, int componentCount) => new(
        CompositionFunction.Constant(temperature, componentCount),
        CompositionFunction.Constant(1 / density, componentCount));
}

/// <summary>
/// A function of the composition with its partial derivatives. All mole fractions are varied independently of each other.
/// </summary>
/// <param name="value">The value.</param>
/// <param name="first">The derivative by x_i at [i].</param>
/// <param name="second">The derivative by x_i and x_j at [i, j].</param>
/// <param name="third">The derivative by x_i, x_j and x_k at [i, j, k].</param>
internal sealed class CompositionFunction(
    double value, double[]? first = null, double[,]? second = null, double[,,]? third = null)
{
    public double Value => value;

    /// <summary>The derivative by x_i at [i].</summary>
    public double[] First => first ?? throw NotRequested(nameof(First));

    /// <summary>The derivative by x_i and x_j at [i, j].</summary>
    public double[,] Second => second ?? throw NotRequested(nameof(Second));

    /// <summary>The derivative by x_i, x_j and x_k at [i, j, k].</summary>
    public double[,,] Third => third ?? throw NotRequested(nameof(Third));

    /// <summary>A function that does not depend on the composition.</summary>
    public static CompositionFunction Constant(double value, int componentCount) => new(
        value,
        new double[componentCount],
        new double[componentCount, componentCount],
        new double[componentCount, componentCount, componentCount]);

    private static InvalidOperationException NotRequested(string order) =>
        new($"The derivatives of order '{order}' were not requested.");
}
