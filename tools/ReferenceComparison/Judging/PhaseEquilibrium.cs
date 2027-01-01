namespace ReferenceComparison.Judging;

/// <summary>
/// Tests with the equation of state of the original whether its saturated liquid and vapour are in equilibrium.
/// </summary>
internal static class PhaseEquilibrium
{
    /// <summary>
    /// The slope dp/drho is zero at the critical point, and many equations miss that by this fraction of R T.
    /// </summary>
    private const double RoundingOfSlope = 1e-7;

    /// <summary>
    /// Whether liquid and vapour, as the original gives them for the inputs, contradict each other: their Gibbs
    /// energies or pressures differ, a pressure is negative, or one of the phases is unstable.
    /// </summary>
    /// <param name="evidence">A question with the quality as one of its inputs.</param>
    /// <param name="largestError">Allowed difference of g / (R T), and relative one of the pressures.</param>
    public static bool IsViolated(Evidence evidence, double largestError)
    {
        if (evidence.Ask("T") is not { } temperature)
        {
            return false;
        }

        return evidence.For("P").AskAt(Saturated(evidence, 0)) is <= 0
            || (evidence.For("Dmolar").AskAt(Saturated(evidence, 0)) is { } liquid
                && evidence.For("Dmolar").AskAt(Saturated(evidence, 1)) is { } vapour
                && ErrorOf(evidence, temperature, liquid, vapour) > largestError);
    }

    /// <summary>
    /// Whether liquid and vapour are the same although the density is not the critical one. Twice the same fluid
    /// fulfils all equations for equilibrium, but it is not a solution.
    /// </summary>
    public static bool IsTrivial(Evidence evidence)
    {
        const double Same = 1e-6;
        const double Different = 1e-3;
        return evidence.For("Dmolar").AskAt(Saturated(evidence, 0)) is { } liquid
            && evidence.For("Dmolar").AskAt(Saturated(evidence, 1)) is { } vapour
            && Math.Abs(liquid / vapour - 1) < Same
            && Math.Abs(liquid / evidence.Fluid.CriticalMolarDensity - 1) > Different;
    }

    /// <summary>The same inputs with another quality.</summary>
    /// <remarks>
    /// Pressure and quality lead to another pair of phases than the temperature that is found from them.
    /// </remarks>
    private static Inputs Saturated(Evidence evidence, double quality)
    {
        string other = evidence.Inputs.Has("P") ? "P" : "T";
        double value = evidence.Inputs.Has(other) ? evidence.Inputs.ValueOf(other) : evidence.Ask("T") ?? double.NaN;
        return new Inputs(other, value, "Q", quality);
    }

    /// <summary>
    /// The larger one of the difference of g / (R T) and the relative difference of the pressures. It is infinite for
    /// an unstable phase.
    /// </summary>
    /// <remarks>
    /// The pressure of a cold liquid is a small difference of large terms. So the difference of the pressures is
    /// measured against rho R T of the liquid, and it says something about warm fluids only.
    /// </remarks>
    public static double? ErrorOf(Evidence evidence, double temperature, double liquid, double vapour)
    {
        double? ValueAt(string output, double density, string phase) =>
            evidence.For(output).AskAt(new Inputs("T", temperature, "Dmolar", density, phase));

        double thermalEnergy = evidence.Fluid.GasConstant * temperature;
        double lowestSlope = -RoundingOfSlope * thermalEnergy;
        if (!(ValueAt("d(P)/d(Dmolar)|T", liquid, "liquid") >= lowestSlope
            && ValueAt("d(P)/d(Dmolar)|T", vapour, "gas") >= lowestSlope))
        {
            return double.PositiveInfinity;
        }

        double? gibbs = ValueAt("Gmolar", liquid, "liquid") - ValueAt("Gmolar", vapour, "gas");
        double? pressure = ValueAt("P", liquid, "liquid") - ValueAt("P", vapour, "gas");
        return Math.Max(
            Math.Abs(gibbs ?? 0) / thermalEnergy, Math.Abs(pressure ?? 0) / (liquid * thermalEnergy));
    }
}
