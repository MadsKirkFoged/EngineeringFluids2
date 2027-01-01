namespace CoolPropSharp.Helmholtz;

/// <summary>
/// One additive contribution to the reduced Helmholtz energy. Both the ideal-gas part and the residual part of an
/// equation of state are sums of such terms.
/// </summary>
internal interface IHelmholtzTerm
{
    /// <summary>
    /// Adds the value of this term and all its derivatives up to total order four to <paramref name="sum"/>.
    /// </summary>
    /// <param name="tau">Inverse reduced temperature, T_reducing / T. Must be positive.</param>
    /// <param name="delta">Reduced density, rho / rho_reducing. Must be positive.</param>
    /// <param name="sum">The running total of the equation of state.</param>
    void AddTo(ref HelmholtzDerivatives sum, double tau, double delta);

    /// <summary>
    /// Like <see cref="AddTo"/>, but only for the derivatives that <see cref="HelmholtzDerivatives"/> calls the usual ones, and
    /// the fourth by delta. The others may be added or left out. This is for terms that can save much time with it.
    /// </summary>
    void AddUsualTo(ref HelmholtzDerivatives sum, double tau, double delta) => AddTo(ref sum, tau, delta);

    /// <summary>
    /// Prepares the derivative by delta for densities that are used again at many temperatures, as those of a fit are. This is for
    /// terms that can save much time with it.
    /// </summary>
    /// <param name="deltas">The reduced densities. All must be positive.</param>
    /// <returns>The derivative as a function of tau and the index of the density. It is at least as accurate as a fit needs.</returns>
    Func<double, int, double> SlopesAt(double[] deltas) => (tau, index) =>
    {
        var sum = new HelmholtzDerivatives();
        AddUsualTo(ref sum, tau, deltas[index]);
        return sum.Delta;
    };
}
