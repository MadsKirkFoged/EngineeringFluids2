namespace CoolPropSharp.Helmholtz;

/// <summary>
/// The first four derivatives of a Helmholtz energy by the reduced density delta, the k-th one multiplied by delta^k. The pressure
/// and its slopes follow from them.
/// </summary>
internal readonly record struct DensityDerivatives(double First, double Second, double Third, double Fourth)
{
    /// <summary>Takes these derivatives out of a complete set, which must be multiplied by powers of delta.</summary>
    public static DensityDerivatives Of(in HelmholtzDerivatives alpha) =>
        new(alpha.Delta, alpha.DeltaDelta, alpha.DeltaDeltaDelta, alpha.DeltaDeltaDeltaDelta);

    /// <summary>The derivatives of the sum of two energies.</summary>
    public static DensityDerivatives operator +(DensityDerivatives a, DensityDerivatives b) =>
        new(a.First + b.First, a.Second + b.Second, a.Third + b.Third, a.Fourth + b.Fourth);
}
