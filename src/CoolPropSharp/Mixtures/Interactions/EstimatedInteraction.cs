using CoolPropSharp.Data;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Mixtures.Interactions;

/// <summary>Estimates the interaction of two fluids from their properties.</summary>
internal static class EstimatedInteraction
{
    private static readonly BinaryInteraction s_lorentzBerthelot = new()
    {
        TemperatureBeta = 1,
        TemperatureGamma = 1,
        VolumeBeta = 1,
        VolumeGamma = 1,
    };

    /// <summary>The parameters of two fluids according to a rule.</summary>
    public static BinaryInteraction Of(FluidData first, FluidData second, InteractionEstimate rule)
    {
        BinaryInteraction parameters = rule switch
        {
            InteractionEstimate.Linear => Linear(CriticalPointOf(first), CriticalPointOf(second)),
            InteractionEstimate.LorentzBerthelot => s_lorentzBerthelot,
            InteractionEstimate.LemmonMcLinden => LemmonMcLindenRule.Of(first, second),
            _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "There is no such rule."),
        };
        return parameters with { Estimate = rule };
    }

    /// <summary>
    /// With these gammas, the reducing temperature and volume are linear in the mole fractions if the reducing constants
    /// are the critical ones, as for most fluids.
    /// </summary>
    private static BinaryInteraction Linear(
        (double Temperature, double Volume) first, (double Temperature, double Volume) second) =>
        s_lorentzBerthelot with
        {
            TemperatureGamma = (first.Temperature + second.Temperature)
                / (2 * Math.Sqrt(first.Temperature * second.Temperature)),
            VolumeGamma = 4 * (first.Volume + second.Volume)
                / Math.Pow(Math.Cbrt(first.Volume) + Math.Cbrt(second.Volume), 3),
        };

    /// <summary>The critical point that <see cref="PureFluidModel.Constant"/> reports.</summary>
    private static (double Temperature, double Volume) CriticalPointOf(FluidData fluid)
    {
        FluidLimits limits = new PureFluidEquations(fluid, PureFluidOptions.Default).Limits;
        return (limits.CriticalTemperature, 1 / limits.CriticalDensity);
    }
}
