using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>Errors of the original with liquid and vapour in equilibrium. Blends have their own list.</summary>
internal static class SaturationDefects
{
    /// <summary>
    /// This one comes before all others. Every output is wrong at a wrong temperature, and the others can only be
    /// examined at the right one.
    /// </summary>
    public static readonly DefectRule WrongTemperature = new(
        "03-17.5c", "Where a fitted saturation curve is not steady, a temperature that does not fit is found",
        e => !LowLevelOutputs.IsAncillary(e.Question.Output) && UnsteadySaturation.IsTemperatureWrong(e))
    {
        SameQuestion = UnsteadySaturation.FromTemperature,
    };

    public static readonly DefectRule[] All =
    [
        new("Critical point", "The published critical point is refused if the saturation curve ends a rounding error below it",
            e => e.OnlyWeAnswer && e.Inputs.HasQuality
                && (IsJustAbove(e, "T", e.Fluid.CriticalTemperature) || IsJustAbove(e, "P", e.Fluid.CriticalPressure)))
        {
            RepairedValue = ValueAtEndOfCurve,
        },

        new("05-B10", "Properties of a uniform fluid are given for a mixture of liquid and vapour",
            e => e.Original.IsValue && e.Ask("Q") is > 0 and < 1
                && MixtureProperties.NeedUniformFluid(e.Question.Output))
        {
            RefusalIsRight = true,
            RepairedValue = MixtureProperties.RightValue,
        },

        new("05-B2", "Derivatives along saturation are wrong between liquid and vapour",
            e => OutputKinds.IsAlongSaturation(e.Question.Output) && e.Ask("Q") is > 0 and < 1)
        {
            RepairedValue = SaturationDerivatives.OfMixture,
        },

        new("03-17.2", "Pressure and density of a cold compressed liquid are taken for a saturated state",
            IsColdLiquidTakenForSaturated),

        new("03-17.5a", "Below the lowest temperature, liquid and vapour are given that are not in equilibrium",
            e => e.OnlyOriginalAnswers && e.Inputs.HasQuality && e.Ask("T") < e.Fluid.MinimumTemperature
                && PhaseEquilibrium.IsViolated(e, LargestExtrapolationError))
        {
            RefusalIsRight = true,
        },

        new("03-17.5a", "Below the lowest temperature, a gas is taken for boiling at a negative pressure",
            e => e.Inputs.Has("T") && e.Inputs.ValueOf("T") < e.Fluid.MinimumTemperature
                && e.Original.IsValue && e.Ask("P") <= 0 && e.Ask("Q") is >= 0 and <= 1),

        new("03-17.5b", "Below its lowest vapour pressure a gas is taken for boiling",
            e => e.Inputs.Has("P") && e.Original.IsValue && !e.Inputs.HasQuality && e.Ask("Q") is >= 0 and <= 1
                && e.Inputs.ValueOf("P")
                    < e.For("P").AskAt(new Inputs("T", e.Fluid.MinimumTemperature, "Q", 1)) * (1 - 1e-4)),


        new("03-17.5d", "At an extremely low pressure, a saturated vapour has two pressures",
            e => e.Inputs is { HasDensity: true, HasEnergy: true } && e.Original.IsValue
                && IsVapourWithTwoPressures(e))
        {
            // Rounding decides whether the density still belongs to the gas or already to the mixture.
            HasSeveralSolutions = true,
        },

        new("03-17.9", "Without superancillary functions, liquid and gas are confused close to saturation",
            e => e.Inputs.Are("T", "P") && !e.Fluid.IsPseudoPure && e.Inputs.ImposedPhase is null && IsWrongPhase(e)),

        new("03-17.9", "Without superancillary functions, the calculated liquid and vapour are not in equilibrium",
            e => !e.Fluid.IsPseudoPure && e.Original.IsValue && e.Ours.IsValue && e.Inputs.HasQuality
                && (PhaseEquilibrium.IsViolated(e, LargestIterationError) || PhaseEquilibrium.IsTrivial(e))),
    ];

    /// <summary>
    /// Difference of g / (R T) between liquid and vapour. It is the relative error of the vapour pressure.
    /// </summary>
    private const double LargestExtrapolationError = 1e-4;

    /// <inheritdoc cref="LargestExtrapolationError"/>
    private const double LargestIterationError = 1e-10;

    private static bool IsJustAbove(Evidence e, string input, double critical)
    {
        const double Rounding = 1e-12;
        return e.Inputs.Has(input) && e.Inputs.ValueOf(input) / critical - 1 is > 0 and <= Rounding;
    }

    /// <summary>
    /// What the original has at the end of the curve. If it refuses the critical point itself, it is asked just below. Liquid and vapour
    /// still differ there by some millionths, but a mixture of half of each already is the critical fluid.
    /// </summary>
    private static double? ValueAtEndOfCurve(Evidence e)
    {
        const double JustBelow = 1 - 3e-12;
        (string known, double critical) = e.Inputs.Has("T") ? ("T", e.Fluid.CriticalTemperature) : ("P", e.Fluid.CriticalPressure);
        double quality = e.Inputs.ValueOf(e.Inputs.Has("Q") ? "Q" : "Qmass");
        return e.AskAt(new Inputs(known, critical, "Q", quality))
            ?? e.AskAt(new Inputs(known, JustBelow * critical, "Q", 0.5));
    }

    /// <summary>
    /// The original compares the quality with an absolute limit of 1e-9. The vapour of a cold liquid can be so thin
    /// that even a clearly compressed liquid stays below it.
    /// </summary>
    private static bool IsColdLiquidTakenForSaturated(Evidence e)
    {
        if (!(e.Inputs.HasDensity && e.Inputs.Has("P") && e.Original.IsValue && e.Ask("Q") is >= -1e-9 and <= 1e-9))
        {
            return false;
        }

        string densityName = e.Inputs.Has("Dmolar") ? "Dmolar" : "Dmass";
        double? saturatedDensity = e.For(densityName).AskAt(new Inputs("P", e.Inputs.ValueOf("P"), "Q", 0));
        return e.Inputs.ValueOf(densityName) > saturatedDensity;
    }

    /// <summary>
    /// Whether the original gives a liquid below the vapour pressure, or a gas above it. The vapour pressure is that of
    /// the original itself.
    /// </summary>
    private static bool IsWrongPhase(Evidence e)
    {
        const double Clearly = 1e-6;
        double? vapourPressure = e.For("P").AskAt(new Inputs("T", e.Inputs.ValueOf("T"), "Q", 0));
        double? difference = e.Inputs.ValueOf("P") / vapourPressure - 1;
        bool isLiquid = e.Ask("Dmolar") > e.Fluid.CriticalMolarDensity;
        return isLiquid ? difference < -Clearly : difference > Clearly;
    }

    /// <summary>
    /// Whether the state is a saturated vapour whose pressure and density contradict each other. So thin a gas is
    /// ideal, but at 222 K the tables of propylene glycol give a density that belongs to an eighth of the pressure.
    /// </summary>
    private static bool IsVapourWithTwoPressures(Evidence e)
    {
        const double ExtremelyThin = 1e-8; // Critical densities
        if (e.Ask("T") is not { } temperature || e.Ask("Dmolar") is not { } density
            || density > ExtremelyThin * e.Fluid.CriticalMolarDensity)
        {
            return false;
        }

        double? Vapour(string output) => e.For(output).AskAt(new Inputs("T", temperature, "Q", 1));
        double? idealPressure = density * e.Fluid.GasConstant * temperature;
        return Math.Abs(Vapour("Dmolar") / density - 1 ?? 1) < 1e-9
            && Math.Abs(idealPressure / Vapour("P") - 1 ?? 0) > 1e-3;
    }
}
