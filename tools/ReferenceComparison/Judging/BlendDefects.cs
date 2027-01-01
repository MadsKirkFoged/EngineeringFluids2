using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Errors of the original with blends that are treated as one fluid, such as air or R410A. Most of them have one cause:
/// for some inputs the original finds liquid and vapour with fitted bubble and dew curves, for others with equal Gibbs
/// energies, which do not describe a blend.
/// </summary>
internal static class BlendDefects
{
    /// <summary>Relative. An ordinary solution fits a million times better.</summary>
    private const double Contradiction = 1e-6;

    public static readonly DefectRule[] All =
    [
        Of("03-17.7a", "Boiling blends are taken for a single phase",
            IsTakenForUniform) with
        {
            HasSeveralSolutions = true,
        },

        Of("03-17.7b", "Properties of a boiling fluid are given for a blend that does not boil",
            e => e.Question.Output is "surface_tension" or "Qmass" && IsTakenForBoiling(e)) with
        {
            RefusalIsRight = true,
        },

        Of("03-17.7b", "A blend outside of its bubble and dew curves is taken for boiling",
            IsTakenForBoiling) with
        {
            RepairedValue = e => e.AskAt(BlendStates.SinglePhaseOf(e)),
        },

        Of("03-17.7c", "Boiling blends are taken for a uniform fluid close to saturation",
            e => !e.Ours.IsValue && IsBoiling(e) && MixtureProperties.NeedUniformFluid(e.Question.Output)) with
        {
            RefusalIsRight = true,
        },

        Of("03-17.7c", "Boiling blends are solved with equal Gibbs energies instead of the bubble and dew curves",
            IsBoiling) with
        {
            // Compressing a cold liquid may raise its enthalpy as much as evaporating a little of it.
            HasSeveralSolutions = true,
            RepairedValue = BlendStates.RightValue,
        },

        Of("03-17.7d", "Blends boil at pressures that their bubble and dew curves do not reach",
            e => e.OnlyOriginalAnswers && e.Inputs.Has("P") && e.Inputs.HasQuality
                && BlendStates.IsAboveHighestPressure(e)) with
        {
            RefusalIsRight = true,
        },

        Of("03-17.7d", "The temperature of a boiling blend belongs to another pressure, or is above the critical one",
            HasWrongBoilingTemperature) with
        {
            RepairedValue = e => e.AskUs("T") is { } temperature && IsSaturatedAt(e, temperature)
                ? e.AskAt(new Inputs("T", temperature, "Q", e.Inputs.Quality))
                : null,
        },

        Of("03-17.7e", "Pressure and quality from enthalpy and entropy belong to another state of the blend",
            e => e.Inputs.HasEnthalpyAndEntropy && ContradictsItself(e)),

        Of("03-17.7f", "A gas close to the dew curve has the quality of a saturated vapour",
            e => e.Question.Output is "Q" or "Qmass" && IsGasWithQuality(e)) with
        {
            RefusalIsRight = true,
            RepairedValue = _ => -1,
        },

        Of("03-17.7f", "A supercritical liquid has the quality of a saturated vapour",
            e => e.Question.Output is "Q" or "Qmass" && e.Ask("Q") is 1
                && e.Ask("Phase") is Phases.SupercriticalLiquid) with
        {
            RefusalIsRight = true,
            RepairedValue = _ => -1,
        },

        Of("03-17.1", "Enthalpy and entropy of a boiling blend lead to a negative pressure",
            e => e.Inputs.HasEnthalpyAndEntropy && e.Ask("P") is <= 0),

        Of("03-17.7g", "Slopes of the saturation curve are calculated from the rounding errors of two equal phases",
            e => e.OnlyOriginalAnswers && OutputKinds.IsAlongSaturation(e.Question.Output) && HasEqualPhases(e)) with
        {
            RefusalIsRight = true,
        },

        Of("03-17.3", "At a given temperature and quality, only one of the two phases of a blend is calculated",
            e => e.OnlyWeAnswer && e.Inputs.HasQuality && e.Inputs.Has("T")
                && OutputKinds.NeedBothPhases(e.Question.Output)) with
        {
            RepairedValue = BlendStates.ValueAtSamePressure,
        },

        Of("03-17.3", "The splined density of a blend fails, because it needs a temperature and a quality",
            e => e.OnlyWeAnswer && LowLevelOutputs.OfMixture.Contains(e.Question.Output)),

        Of("03-17.3", "Density and quality fail for blends",
            e => e.OnlyWeAnswer && e.Inputs.HasQuality && e.Inputs.HasDensity),

        Of("03-17.4", "Density with h, s or u fails for boiling blends",
            e => e.OnlyWeAnswer && e.Inputs.HasDensity && e.Inputs.HasEnergy),
    ];

    /// <summary>
    /// The temperature of the state that the original found. If the original contradicts it with its own bubble or dew curve
    /// but confirms ours, this is ours.
    /// </summary>
    public static double? RightTemperature(Evidence e) =>
        e.Fluid.IsPseudoPure && HasWrongBoilingTemperature(e)
        && e.AskUs("T") is { } ours && IsSaturatedAt(e, ours)
            ? ours
            : e.Ask("T");

    private static bool HasWrongBoilingTemperature(Evidence e) =>
        e.Inputs.Has("P") && e.Inputs.HasQuality && e.Inputs.Quality is 0 or 1 && e.Original.IsValue
        && e.Ask("T") is { } temperature && !IsSaturatedAt(e, temperature);

    /// <summary>A defect that no pure fluid has.</summary>
    private static DefectRule Of(string reference, string title, Func<Evidence, bool> explains) =>
        new(reference, title, e => e.Fluid.IsPseudoPure && explains(e));

    /// <summary>
    /// Whether the original finds the given pressure on its bubble or dew curve at a temperature.
    /// </summary>
    private static bool IsSaturatedAt(Evidence e, double temperature) =>
        BlendStates.PressureOfSaturation(e, temperature) is { } pressure
        && Math.Abs(pressure / e.Inputs.ValueOf("P") - 1) <= Contradiction;

    /// <summary>
    /// Whether the original finds the same density for liquid and vapour. Their difference is the denominator of the
    /// slope of the saturation curve.
    /// </summary>
    private static bool HasEqualPhases(Evidence e)
    {
        const double Rounding = 1e-7;
        double? Density(double quality) => e.Ask("P") is { } pressure
            ? e.For("Dmolar").AskAt(new Inputs("P", pressure, "Q", quality))
            : null;
        return Math.Abs(Density(0) / Density(1) - 1 ?? 1) <= Rounding;
    }

    /// <summary>Whether the blend boils. To impose two phases then changes nothing.</summary>
    private static bool IsBoiling(Evidence e) =>
        IsTemperatureWithOther(e.Inputs) && e.Inputs.ImposedPhase is null or "twophase" && BlendStates.IsBoiling(e);

    private static bool IsTakenForBoiling(Evidence e) =>
        IsTemperatureWithOther(e.Inputs) && e.Inputs.ImposedPhase is null
        && e.Ask("Phase") is Phases.TwoPhase && !BlendStates.IsBoiling(e);

    private static bool IsTemperatureWithOther(Inputs inputs) =>
        inputs.Has("T") && (inputs.HasDensity || inputs.HasEnergy);

    /// <summary>
    /// Whether the state that the original found lies between its own curves for bubble and dew pressure.
    /// </summary>
    private static bool IsTakenForUniform(Evidence e) =>
        !e.Inputs.Has("T") && !e.Inputs.HasQuality && !e.Inputs.Has("P")
        && e.Ask("T") is { } temperature && e.Ask("Dmolar") is { } density
        && BlendStates.IsBoiling(
            e with { Question = e.Question.At(new Inputs("T", temperature, "Dmolar", density)) });

    /// <summary>Whether the original gives another enthalpy for the pressure and quality of its answer, or no blend boils there.</summary>
    private static bool ContradictsItself(Evidence e)
    {
        if (e.Ask("P") is not { } pressure || e.Ask("Q") is not (>= 0 and <= 1 and var quality))
        {
            return false;
        }

        var found = new Inputs("P", pressure, "Q", quality);
        double? enthalpy = e.For("Hmolar").AskAt(found);
        double size = e.Fluid.GasConstant * e.Fluid.CriticalTemperature;
        return enthalpy is null
            ? BlendStates.IsAboveHighestPressure(e with { Question = e.Question.At(found) })
            : Math.Abs(enthalpy - e.Ask("Hmolar") ?? 0) > Contradiction * size;
    }

    /// <summary>
    /// Whether the original calls the state a gas, and rightly so, because it is thinner than its own saturated vapour
    /// of the same temperature.
    /// </summary>
    private static bool IsGasWithQuality(Evidence e) =>
        e.Ask("Phase") is Phases.Gas && e.Ask("Q") is 1 && e.Ask("T") is { } temperature
        && e.Ask("Dmolar") / e.For("Dmolar").AskAt(new Inputs("T", temperature, "Q", 1)) < 1 - Contradiction;
}
