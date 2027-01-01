using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>Errors of the original in the calculation of an output at a state that it has found.</summary>
internal static class OutputDefects
{
    private const int UnknownPotential = 99_999_999;

    public static readonly DefectRule[] All =
    [
        new("02-7.3", "The third virial coefficient loses most of its digits to rounding",
            e => e.Ours.IsValue && e.Question.Output.ToUpperInvariant() is "CVIRIAL" or "DCVIRIAL_DT")
        {
            RepairedValue = e => ThirdVirialCoefficient.RightValue(e, BlendDefects.RightTemperature(e)),
            NaturalSize = ThirdVirialCoefficient.NaturalSize,
        },

        new("02-7.4", "The compressibility factor of a cold liquid loses most of its digits to rounding",
            e => e.Question.Output is "Z" && Math.Abs(e.Original.Value) < 0.01)
        {
            RepairedValue = MixtureProperties.RightValue,
        },

        new("01-B-2", "A marker for an unknown ozone depletion potential is returned as a number",
            e => e.Question.Output is "ODP" && e.Original.Value == UnknownPotential)
        {
            RefusalIsRight = true,
        },

        new("01-B-4", "The name R1233ZD(E) is missing, although all others exist in capital letters",
            e => e.OnlyWeAnswer && e.Question.Fluid is "R1233ZD(E)")
        {
            SameQuestion = e => e.Question with { Fluid = "R1233zd(E)" },
        },

        new("05-B1", "The reducing mass density is listed as an output but always refused",
            e => e.OnlyWeAnswer && e.Question.Output is "rhomass_reducing" or "RHOMASS_REDUCING")
        {
            RepairedValue = e => e.Ask("rhomolar_reducing") * e.Ask("molar_mass"),
        },

        new("02-B2", "The chemical potential of a pure fluid is not its Gibbs energy",
            e => e.Question.Output is LowLevelOutputs.ChemicalPotential)
        {
            SameQuestion = e => e.Question.For("Gmolar"),
        },

        new("02-B8", "The splined density has a wrong derivative with respect to pressure",
            e => e.Question.Output is LowLevelOutputs.SplinedDensityPerPressure && e.Original.IsValue)
        {
            RepairedValue = SlopeOfSplinedDensity,
        },

        new("03-14.1", "The quality of a single phase is sometimes reported as 1000 or 10000 instead of -1",
            e => e.Question.Output is "Q" && Math.Abs(e.Original.Value) > 1.001
                && e.Ours is { IsValue: true, Value: -1 })
        {
            RepairedValue = _ => -1,
        },

        new("04-1.3", "A liquid with visible bubbles has the viscosity of a uniform fluid of the average density",
            e => e.Original.IsValue && OutputKinds.IsTransport(e.Question.Output) && e.Ask("Q") is > 0 and < 1)
        {
            RefusalIsRight = true,
            RepairedValue = e => e.Ask("T") is { } temperature && e.Ask("Q") is { } quality
                ? e.For(e.Question.Output).AskAt(new Inputs("T", temperature, "Q", Math.Round(quality)))
                : null,
        },

        new("04-16.1", "The critical enhancement of the conductivity of helium uses a wrong equation",
            e => e.Fluid.Name == "Helium" && OutputKinds.IsConductivity(e.Question.Output)
                && IsNear(e, temperature: 5.18992, within: 0.2, massDensity: 69.158, densityWithin: 0.25)),

        new("04-16.5", "Viscosity and conductivity of many dilute gases are refused",
            DiluteTransport.IsRefused),

        new("04-16.5", "Viscosity and conductivity of some dilute gases depend on the path of a search",
            DiluteTransport.IsArbitrary),

        new("04-16.6", "The critical enhancement of the conductivity of methane tests the wrong limit",
            e => e.Fluid.Name == "Methane" && OutputKinds.IsConductivity(e.Question.Output)
                && e.Ask("T") < 190.55 && Math.Abs(1 - (e.Ask("Dmolar") ?? 0) / 10139.0) < 0.03),
    ];

    /// <summary>From the splined densities of the original at slightly different pressures.</summary>
    private static double? SlopeOfSplinedDensity(Evidence e)
    {
        const double LargestStep = 1e-2;
        const int Halvings = 10;
        if (e.Ask("P") is not { } pressure || e.Ask("Hmolar") is not { } enthalpy
            || e.Ask("T") is not { } temperature
            || MixtureProperties.IsSaturationCurveInexact(e, temperature, allowedError: 1e-8))
        {
            return null;
        }

        double? DensityAt(double p) =>
            e.For(LowLevelOutputs.SplinedDensity).AskAt(new Inputs("Hmolar", enthalpy, "P", p));
        return FiniteDifference.WithBestStep(
            step => (8 * (DensityAt(pressure + step) - DensityAt(pressure - step))
                - (DensityAt(pressure + 2 * step) - DensityAt(pressure - 2 * step))) / (12 * step),
            LargestStep * pressure,
            Halvings);
    }

    private static bool IsNear(
        Evidence e, double temperature, double within, double massDensity, double densityWithin) =>
        e.Ask("T") is { } t && Math.Abs(t / temperature - 1) < within
        && e.Ask("Dmass") is { } density && Math.Abs(density / massDensity - 1) < densityWithin;
}
