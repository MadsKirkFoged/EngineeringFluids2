namespace CoolPropSharp;

/// <summary>
/// Settings that change how the library calculates. The defaults are those of CoolProp 8.1.0.
/// </summary>
/// <remarks>
/// A configuration never changes. To use another one in the functions of <see cref="CoolProp"/>, derive it and
/// assign it:
/// <code>
/// CoolProp.Configuration = CoolProp.Configuration with { UseSuperancillaries = false };
/// </code>
/// The name in capitals in each description is the key of the same setting in CoolProp. Every setting here has an
/// effect. Settings of CoolProp that have no meaning here are left out:
/// <list type="bullet">
/// <item>those for REFPROP, for replacing data in its global library, and for joining lists into one text;</item>
/// <item>SAVE_RAW_TABLES, MAXIMUM_TABLE_DIRECTORY_SIZE_IN_GB, SVDSBTL_SAMPLING_THREADS and the two for the size of its
/// cache of surfaces, which concern how tables are stored and calculated, but not their numbers;</item>
/// <item>MIXTURE_STABILITY_ALGORITHM, CHEBYSHEV_DENSITY_SOLVER and HENRYS_LAW_TO_GENERATE_VLE_GUESSES, which choose
/// between methods for mixtures;</item>
/// <item>ENABLE_MELTING_CALORIC_HS and HSU_D_TWOPHASE_EOS_POLISH, which choose between two ways to the same result. The
/// searches of this library need neither.</item>
/// </list>
/// </remarks>
public sealed record Configuration
{
    /// <summary>The settings of CoolProp 8.1.0.</summary>
    public static Configuration Default { get; } = new();

    /// <summary>
    /// Whether viscosity and thermal conductivity come from the newest published models and not from those of CoolProp, where
    /// both exist. This holds for pure fluids and mixtures, so <see cref="MixtureOptions.UseNewerTransportModels"/> has no
    /// effect here. Its description says what changes for mixtures. CoolProp has no such setting.
    /// </summary>
    public bool UseNewerTransportModels { get; init; }

    // ---- Pure fluids. ----

    /// <summary>
    /// Whether inputs below the melting line, below the lowest temperature or outside the saturation curve are
    /// refused. (The opposite of DONT_CHECK_PROPERTY_LIMITS)
    /// </summary>
    public bool CheckPropertyLimits { get; init; } = true;

    /// <summary>
    /// Whether saturation and the critical point come from superancillary functions, which are fast and accurate to
    /// the last digits. Otherwise they are iterated. (ENABLE_SUPERANCILLARIES)
    /// </summary>
    public bool UseSuperancillaries { get; init; } = true;

    /// <summary>
    /// Whether a temperature within 1e-6 K of the highest saturation temperature counts as critical.
    /// (CRITICAL_WITHIN_1UK)
    /// </summary>
    public bool TreatNearlyCriticalAsCritical { get; init; } = true;

    /// <summary>
    /// Whether saturated densities close to the critical point come from splines. (CRITICAL_SPLINES_ENABLED)
    /// </summary>
    public bool UseCriticalSplines { get; init; } = true;

    // ---- Mixtures and cubic equations. ----

    /// <summary>
    /// The settings that only mixtures and cubic equations have. <see cref="MixtureOptions.CheckLimits"/> has no effect
    /// here, because <see cref="CheckPropertyLimits"/> holds for all kinds of models. The same is true for
    /// <see cref="MixtureOptions.UseNewerTransportModels"/> and <see cref="UseNewerTransportModels"/>.
    /// </summary>
    public MixtureOptions Mixtures
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value), $"{nameof(Mixtures)} must not be null.");
    } = MixtureOptions.Default;

    /// <summary>
    /// The folder with the three files that <see cref="UnifacLibrary.Load"/> describes, or null. Only fluids with
    /// "VTPR::" in front need them. (VTPR_UNIFAC_PATH)
    /// </summary>
    public string? UnifacFolder { get; init; }

    // ---- Incompressible liquids. ----

    /// <summary>
    /// Whether density and heat capacity of incompressible liquids come from the newer Chebyshev fits and not from the
    /// polynomials of older releases. (INCOMP_PREFER_CHEBYSHEV_CALORIC)
    /// </summary>
    public bool PreferChebyshevFits { get; init; } = true;

    // ---- Tables. ----

    /// <summary>
    /// The size of the tables of the BICUBIC and TTSE backends. Options in the fluid string take precedence.
    /// (TABULAR_NX, TABULAR_NY)
    /// </summary>
    public GridTableOptions GridTables
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value), $"{nameof(GridTables)} must not be null.");
    } = GridTableOptions.Default;

    /// <summary>
    /// A folder in which the tables of all three backends are kept for the next time, or null to keep them in memory
    /// only. The original, in contrast, writes files below the home folder of the user when no other folder is given.
    /// (ALTERNATIVE_TABLES_DIRECTORY, ALTERNATIVE_SVDTABLES_DIRECTORY)
    /// </summary>
    public string? TableFolder { get; init; }

    /// <summary>
    /// Whether <see cref="CoolProp.PropsSI(string, string, double, string, double, string)"/> accepts surfaces, the SVDSBTL
    /// backend (see <see cref="SurfaceModel"/>), although the first call then calculates tables. (ALLOW_SVDSBTL_IN_PROPSSI)
    /// </summary>
    public bool AllowSurfacesInPropsSI { get; init; }

    // ---- Text. ----

    /// <summary>
    /// Decimal separator of the fractions in "Methane[0.9]&amp;Ethane[0.1]". A concentration in percent always uses
    /// a point. (FLOAT_PUNCTUATION)
    /// </summary>
    public char FractionDecimalSeparator { get; init; } = '.';
}
