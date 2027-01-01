namespace CoolPropSharp;

/// <summary>Settings of a <see cref="MixtureModel"/>. The defaults are those of CoolProp 8.1.0.</summary>
/// <remarks>
/// CoolProp also has settings that choose between two ways to the same result, for example two tests of stability. They are
/// left out. The name in capitals is the key of the setting in CoolProp.
/// </remarks>
/// <exception cref="ArgumentOutOfRangeException">A number is not positive and finite.</exception>
public sealed record MixtureOptions
{
    /// <summary>The usual settings.</summary>
    public static MixtureOptions Default { get; } = new();

    /// <summary>
    /// Whether states outside the range of the equations are refused. (The opposite of DONT_CHECK_PROPERTY_LIMITS)
    /// </summary>
    /// <remarks>
    /// Like the original, the GERG models refuse a temperature outside their range. An <see cref="Aga8DetailModel"/> also refuses a
    /// pressure outside of it, and a density that is far from that of GERG-2008. A mixture of other equations is
    /// calculated anyway, because their ranges are different. Compare the temperature with the constants
    /// <see cref="Property.MinimumTemperature"/> and <see cref="Property.MaximumTemperature"/> of the model if it matters.
    /// </remarks>
    public bool CheckLimits { get; init; } = true;

    /// <summary>
    /// Whether a mixture has the universal gas constant. Otherwise it has the average of the slightly different gas
    /// constants that belong to the equations of its components. (NORMALIZE_GAS_CONSTANTS)
    /// </summary>
    public bool UseUniversalGasConstant { get; init; } = true;

    /// <summary>The universal gas constant in J/(mol·K). (R_U_CODATA)</summary>
    public double UniversalGasConstant { get; init => field = Positive(value, nameof(UniversalGasConstant)); } = 8.31446261815324;

    /// <summary>
    /// The rule for pairs of components without fitted parameters, or null to refuse mixtures that contain one. In
    /// CoolProp, <c>apply_simple_mixing_rule</c> adds an estimate to its global tables.
    /// </summary>
    public InteractionEstimate? EstimateForUnknownPairs { get; init; }

    /// <summary>
    /// Whether newer published parameters replace those of CoolProp where both exist.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Hydrogen with argon and with neon: R. Beckmüller, I. H. Bell, M. Thol, E. W. Lemmon and R. Span, Cryogenics 140 (2024) 103817.
    /// CoolProp has no fitted parameters for hydrogen with argon.
    /// </para>
    /// <para>
    /// Ten pairs of EOS-CG-2021, T. Neumann and others, Int. J. Thermophys. 44 (2023) 178: carbon dioxide with argon, carbon monoxide and
    /// sulfur dioxide, water with methane and hydrogen sulfide, sulfur dioxide with oxygen, methane and hydrogen chloride, argon with
    /// ammonia, and chlorine with hydrogen chloride.
    /// </para>
    /// </remarks>
    public bool UseNewerInteractions { get; init; }

    /// <summary>
    /// Whether viscosity and thermal conductivity come from the newest published models and not from the rough estimate of
    /// CoolProp.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This changes a <see cref="MultiFluidModel"/>. Its viscosity and conductivity come from the residual entropy then: X. Yang et
    /// al., Int. J. Thermophys. 43 (2022) 183, and Z. Li et al., Ind. Eng. Chem. Res. 63 (2024) 18160. Two thirds of the measured
    /// viscosities of mixtures are within 8 %, and of the conductivities within 4.6 %. Liquids with water are much worse: by up to
    /// 45 % for the viscosity with methanol.
    /// </para>
    /// <para>
    /// A component without parameters is refused, but most fluids have some, even many without a correlation in CoolProp. A dense
    /// state is refused if a component was only measured at lower densities, such as hydrogen in a cold liquid. A pure
    /// fluid keeps its own correlations, so the values of a mixture that is nearly pure differ from it by several percent.
    /// </para>
    /// <para>
    /// A <see cref="GergModel"/> and the <see cref="AmmoniaWaterModel"/> use the newer models in any case, because CoolProp has no
    /// estimate for them. Models with a cubic equation or PC-SAFT have no transport properties.
    /// </para>
    /// </remarks>
    public bool UseNewerTransportModels { get; init; }

    /// <summary>The pressure in Pa at which a phase envelope starts. (PHASE_ENVELOPE_STARTING_PRESSURE_PA)</summary>
    public double EnvelopeStartingPressure { get; init => field = Positive(value, nameof(EnvelopeStartingPressure)); } = 100;

    /// <summary>
    /// The reduced density at which the search for critical points starts. No critical point below it is found.
    /// (SPINODAL_MINIMUM_DELTA)
    /// </summary>
    public double LowestReducedCriticalDensity
    {
        get;
        init => field = Positive(value, nameof(LowestReducedCriticalDensity));
    } = 0.5;

    /// <summary>
    /// Whether every critical point with a positive pressure counts as stable without a test.
    /// (ASSUME_CRITICAL_POINT_STABLE)
    /// </summary>
    public bool AssumeCriticalPointsAreStable { get; init; }

    private static double Positive(double value, string option) => value > 0 && double.IsFinite(value)
        ? value
        : throw new ArgumentOutOfRangeException(option, InvariantText.Of($"{option} must be positive and finite, but it is {value}."));
}
