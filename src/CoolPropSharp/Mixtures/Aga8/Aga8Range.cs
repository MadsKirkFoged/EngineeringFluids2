namespace CoolPropSharp;

/// <summary>
/// Compositions and conditions for which <see cref="Aga8DetailModel"/> was found to be accurate. A gas outside of a range is
/// calculated, but with an unknown error.
/// </summary>
public enum Aga8Range
{
    /// <summary>
    /// The normal range of AGA 8 of 1992: -8 °C to 62 °C up to 12 MPa, with an uncertainty of 0.1 % for the density. A later
    /// study of NIST found that it is too wide in places.
    /// </summary>
    Normal,

    /// <summary>Pipeline quality according to AGA 8 of 2017, for which its first part recommends the DETAIL equation.</summary>
    PipelineQuality,

    /// <summary>
    /// Intermediate quality according to AGA 8 of 2017: gases with more of the rare components. For these, AGA 8 recommends
    /// GERG-2008.
    /// </summary>
    IntermediateQuality,

    /// <summary>
    /// Where most gases differ by less than 0.1 % from GERG-2008, at 270 K to 350 K and up to 10 MPa: E. W. Lemmon, PRCI report
    /// PR-381-12604-R01 (2013).
    /// </summary>
    VerifiedUpTo10Megapascal,

    /// <summary>The same up to 2 MPa, where a gas may contain more of most components.</summary>
    VerifiedUpTo2Megapascal,
}
