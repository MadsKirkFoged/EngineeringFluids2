namespace CoolPropSharp.Dielectric;

/// <summary>
/// Two ways to express a dielectric constant as a polarization, which is nearly proportional to the density of the fluid.
/// </summary>
internal static class Polarization
{
    /// <summary>The polarization of Clausius and Mossotti, (e - 1)/(e + 2), for molecules without a dipole moment.</summary>
    /// <returns>The dielectric constant e.</returns>
    public static double SolveClausiusMossotti(double polarization) => (1 + 2 * polarization) / (1 - polarization);

    /// <summary>The polarization of Kirkwood, (e - 1)·(2e + 1)/(9e), which also holds for polar molecules.</summary>
    /// <param name="dielectricConstant">The dielectric constant e.</param>
    public static double Kirkwood(double dielectricConstant) =>
        (dielectricConstant - 1) * (2 * dielectricConstant + 1) / (9 * dielectricConstant);

    /// <summary>The dielectric constant that belongs to a polarization of Kirkwood.</summary>
    public static double SolveKirkwood(double polarization) =>
        (1 + 9 * polarization + 3 * Math.Sqrt((9 * polarization + 2) * polarization + 1)) / 4;
}
