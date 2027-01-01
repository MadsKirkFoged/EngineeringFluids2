namespace ReferenceComparison.Judging;

/// <summary>Groups of outputs that share a defect.</summary>
internal static class OutputKinds
{
    public static bool IsConductivity(string output) =>
        output is "conductivity" or "CONDUCTIVITY" or "L" or "Prandtl" or "PRANDTL";

    public static bool IsTransport(string output) =>
        IsConductivity(output) || output is "viscosity" or "VISCOSITY" or "V";

    public static bool IsAlongSaturation(string output) => output.EndsWith("|sigma", StringComparison.Ordinal);

    /// <summary>
    /// The original weights Gibbs and Helmholtz energy with the quality even when it is 0 or 1. Derivatives along the
    /// saturation curve depend on both phases.
    /// </summary>
    public static bool NeedBothPhases(string output) =>
        output is "G" or "Gmolar" or "Gmass" or "Helmholtzmolar" or "Helmholtzmass" or "GMOLAR" or "GMASS"
        || IsAlongSaturation(output);
}
