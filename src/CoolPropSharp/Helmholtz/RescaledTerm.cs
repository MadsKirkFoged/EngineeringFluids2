namespace CoolPropSharp.Helmholtz;

/// <summary>
/// A part of the Helmholtz energy whose own variables differ from those of the whole equation by constant factors:
/// factor · alpha(tauFactor·tau, deltaFactor·delta).
/// </summary>
/// <remarks>
/// In a mixture, for example, the ideal-gas part of a component depends on T_r,i / T and rho / rho_r,i with the reducing
/// constants of this component. This class translates them, and the chain rule gives the derivatives.
/// </remarks>
/// <param name="inner">The part in its own variables.</param>
/// <param name="factor">Multiplies the part, for example with the mole fraction of the component.</param>
/// <param name="tauFactor">The reducing temperature of the part, divided by that of the equation.</param>
/// <param name="deltaFactor">The reducing density of the equation, divided by that of the part.</param>
internal sealed class RescaledTerm(IHelmholtzTerm inner, double factor, double tauFactor, double deltaFactor)
    : IHelmholtzTerm
{
    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        var own = new HelmholtzDerivatives();
        inner.AddTo(ref own, tauFactor * tau, deltaFactor * delta);

        // Each differentiation by tau gives one tauFactor, and each one by delta one deltaFactor.
        sum.Add(own.MultipliedByPowersOf(tauFactor, deltaFactor), factor);
    }
}
