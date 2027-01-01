using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>Conditions that every state of liquid and vapour must fulfil. No other program is needed to test them.</summary>
internal static class EquilibriumAssert
{
    /// <summary>
    /// Both phases have the same temperature, pressure and fugacities, and together they contain exactly the mixture.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="tolerance">For fugacities and pressures.</param>
    public static void IsEquilibrium(MixtureState state, double tolerance = 1e-9)
    {
        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        (MixtureState liquid, MixtureState vapour) = (state.Liquid!, state.Vapour!);
        double quality = state.VapourQuality!.Value;
        AreClose(liquid.Pressure, vapour.Pressure, tolerance);
        AreClose(state.Pressure, vapour.Pressure, tolerance);
        Assert.AreEqual(liquid.Temperature, vapour.Temperature);
        Assert.IsTrue(liquid.MassDensity > vapour.MassDensity, "The liquid must be denser.");
        Composition whole = state.Model.Composition;
        for (int i = 0; i < whole.Count; i++)
        {
            AreClose(liquid.FugacityOf(i), vapour.FugacityOf(i), tolerance);
            double sum = (1 - quality) * liquid.Model.Composition[i] + quality * vapour.Model.Composition[i];
            AreClose(whole[i], sum, 1e-12);
        }

        AreClose(1 / state.MolarDensity, (1 - quality) / liquid.MolarDensity + quality / vapour.MolarDensity, 1e-12);
    }

    /// <summary>No other phase lowers the Gibbs energy. Compositions of two components are tried one by one.</summary>
    public static void IsStable(MixtureState phase)
    {
        const int Steps = 200;
        double lowest = Enumerable.Range(1, Steps - 1)
            .Min(i => phase.TangentPlaneDistance(new Composition((double)i / Steps, 1 - (double)i / Steps)));
        Assert.IsTrue(lowest > -1e-8, $"A phase with the tangent plane distance {lowest} would form.");
    }

    public static void AreClose(double expected, double actual, double tolerance) =>
        Assert.AreEqual(expected, actual, tolerance * Math.Abs(expected));
}
