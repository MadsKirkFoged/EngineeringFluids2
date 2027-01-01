using CoolPropSharp.Transport.CorrespondingStates;

namespace CoolPropSharp;

/// <summary>Settings of a <see cref="PureFluidModel"/>. The defaults are those of CoolProp 8.1.0.</summary>
public sealed record PureFluidOptions
{
    /// <summary>The usual settings.</summary>
    public static PureFluidOptions Default { get; } = new();

    /// <summary>
    /// Whether temperatures below the melting line or below the lowest temperature of the equation are refused.
    /// </summary>
    public bool CheckLimits { get; init; } = true;

    /// <summary>
    /// Whether saturation and the critical point come from superancillary functions, which are fast and accurate to
    /// the last digits, except for the pressure of very cold fluids: that of propane at 86 K, 0.0002 Pa, is wrong by 0.05 %.
    /// Otherwise, and for fluids without such functions, they are iterated.
    /// </summary>
    public bool UseSuperancillaries { get; init; } = true;

    /// <summary>
    /// Whether a temperature within 1e-6 K of the critical temperature counts as critical when saturation is iterated.
    /// Otherwise the limit is 1e-12 K.
    /// </summary>
    public bool TreatNearlyCriticalAsCritical { get; init; } = true;

    /// <summary>
    /// Whether saturated densities close to the critical point come from splines when saturation is iterated.
    /// </summary>
    public bool UseCriticalSplines { get; init; } = true;

    /// <summary>
    /// Whether viscosity and thermal conductivity come from the newest published models and not from those of CoolProp, where
    /// both exist. A fluid for which CoolProp has no model gets the newer one in any case.
    /// </summary>
    public bool UseNewerTransportModels { get; init; }

    /// <summary>When viscosity and conductivity of a dilute gas are estimated.</summary>
    internal DiluteGasEstimate DiluteGasEstimate { get; init; } = DiluteGasEstimate.WhereNeeded;
}
