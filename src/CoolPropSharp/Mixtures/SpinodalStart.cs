namespace CoolPropSharp.Mixtures;

/// <summary>
/// Where the search for critical points starts and ends. It follows the spinodal, the curve on which a mixture becomes
/// unstable. See section 13.2 of docs/behaviour/08.
/// </summary>
/// <param name="Tau">First guess of T_r / T.</param>
/// <param name="Delta">The value of rho / rho_r at which the search starts.</param>
/// <param name="HighestDelta">The search ends here.</param>
/// <param name="HighestTau">The search ends here.</param>
internal readonly record struct SpinodalStart(double Tau, double Delta, double HighestDelta, double HighestTau)
{
    /// <summary>The values for equations whose reducing state is close to the critical point.</summary>
    /// <param name="lowestDelta"><see cref="MixtureOptions.LowestReducedCriticalDensity"/>.</param>
    public static SpinodalStart ForMultiFluid(double lowestDelta) =>
        new(Tau: 0.66, Delta: lowestDelta, HighestDelta: 5, HighestTau: 5);
}
