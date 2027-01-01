using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures;

/// <summary>
/// The residual Helmholtz energy alphar(tau, delta, x) of a mixture with its derivatives with respect to mole fractions.
/// </summary>
/// <remarks>
/// Each entry contains its own derivatives with respect to tau and delta, which are not multiplied by powers of tau and
/// delta. For example, <c>First[2].DeltaTau</c> is the derivative by x_2, delta and tau. Tau, delta and the other mole
/// fractions are held constant. The convention is explained in <see cref="IMixtureEquation"/>.
/// <para>
/// An equation may leave out derivatives that nobody needs: those of higher than second order by tau and delta together. Only
/// <see cref="Total"/> is complete if no derivative by mole fractions or the third one was requested.
/// </para>
/// </remarks>
/// <param name="total">The residual Helmholtz energy itself.</param>
/// <param name="first">The derivative by x_i at [i].</param>
/// <param name="second">The derivative by x_i and x_j at [i, j]. Both halves of this symmetric matrix are filled.</param>
/// <param name="third">
/// The derivative by x_i, x_j and x_k at [i, j, k], needed up to the first derivative by delta or tau. Null when all are
/// zero, as in every multi-fluid equation.
/// </param>
internal sealed class MixtureResidual(
    HelmholtzDerivatives total,
    HelmholtzDerivatives[]? first = null,
    HelmholtzDerivatives[,]? second = null,
    HelmholtzDerivatives[,,]? third = null)
{
    /// <summary>The residual Helmholtz energy itself.</summary>
    public HelmholtzDerivatives Total => total;

    /// <summary>The derivative by x_i at [i].</summary>
    public HelmholtzDerivatives[] First => first ?? throw NotRequested(nameof(First));

    /// <summary>
    /// Whether the second derivatives are there. An equation that knows them anyway returns them also if only the first ones were
    /// requested, so that nothing has to be evaluated again.
    /// </summary>
    public bool HasSecond => second is not null;

    /// <summary>The derivative by x_i and x_j at [i, j].</summary>
    public HelmholtzDerivatives[,] Second => second ?? throw NotRequested(nameof(Second));

    /// <summary>The derivative by x_i, x_j and x_k at [i, j, k], or null when all are zero.</summary>
    public HelmholtzDerivatives[,,]? Third => third;

    private static InvalidOperationException NotRequested(string order) =>
        new($"The derivatives of order '{order}' were not requested.");
}
