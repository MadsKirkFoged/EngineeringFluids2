using System.Collections.Immutable;
using CoolPropSharp.Mixtures;

namespace CoolPropSharp.Cubics;

/// <summary>
/// The mixing rule of the volume-translated Peng-Robinson equation: J. Ahlers and J. Gmehling, Fluid Phase Equilib. 191 (2001)
/// 177.
/// </summary>
/// <remarks>
/// a/b = sum of x_i·a_i/b_i + G/A, where G is the excess Gibbs energy from the group contributions, and A a constant of the
/// Peng-Robinson equation. The covolume b is the sum of x_i·x_j·b_ij with b_ij^(3/4) = (b_i^(3/4) + b_j^(3/4))/2.
/// </remarks>
/// <param name="components">The constants of the components.</param>
/// <param name="library">The parameters of UNIFAC.</param>
/// <param name="molecules">The groups of the components.</param>
/// <param name="gasConstant">R in J/(mol·K).</param>
internal sealed class UnifacMixing(
    ImmutableArray<CubicComponent> components,
    UnifacLibrary library,
    ImmutableArray<UnifacComponent> molecules,
    double gasConstant) : IMixingRule
{
    /// <summary>The constant A. It belongs to a reference state at a pressure of 101325 Pa.</summary>
    private const double GibbsEnergyFactor = -0.53087;

    private readonly UnifacResidual _residual = new(library, molecules);

    /// <inheritdoc/>
    public CompositionSeries AttractionAt(double tau, ReadOnlySpan<double> fractions, CompositionOrder order)
    {
        CompositionSeries perCovolume = CompositionSeries.Linear(fractions, order, i =>
        {
            PowerSeries root = components[i].RootOfAttractionAt(tau);
            return 1 / components[i].Covolume * (root * root);
        });

        if (components.Length > 1)
        {
            PowerSeries rt = gasConstant * CubicMixtureEquation.ReducingTemperature
                * PowerSeries.Variable(tau).Reciprocal();
            perCovolume += 1 / GibbsEnergyFactor * rt * _residual.At(tau, fractions, order);
        }

        return CovolumeOf(fractions).ToSeries(order) * perCovolume;
    }

    /// <inheritdoc/>
    public MixtureVolume CovolumeOf(ReadOnlySpan<double> fractions) => MixtureVolume.Quadratic(
        fractions, (i, j) => CovolumeOfPair(components[i].Covolume, components[j].Covolume));

    /// <inheritdoc/>
    public IMixingRule With(ImmutableArray<CubicComponent> others) =>
        new UnifacMixing(others, library, molecules, gasConstant);

    /// <inheritdoc/>
    public IMixingRule Among(IReadOnlyList<int> chosen) => new UnifacMixing(
        [.. chosen.Select(i => components[i])], library, [.. chosen.Select(i => molecules[i])], gasConstant);

    private static double CovolumeOfPair(double b1, double b2)
    {
        const double Exponent = 0.75;
        return b1 == b2
            ? b1
            : Math.Pow((Math.Pow(b1, Exponent) + Math.Pow(b2, Exponent)) / 2, 1 / Exponent);
    }
}
