namespace CoolPropSharp;

/// <summary>
/// A rule that estimates the <see cref="BinaryInteraction"/> of two components for which no parameters were fitted to
/// measurements. The result can be far from the truth, so use it only when nothing better exists.
/// </summary>
public enum InteractionEstimate
{
    /// <summary>
    /// The reducing temperature is close to linear in the mole fractions, and so is the reducing molar volume. Proposed by
    /// O. Kunz and W. Wagner, J. Chem. Eng. Data 57 (2012) 3032.
    /// </summary>
    Linear,

    /// <summary>The mixing rules of Lorentz and Berthelot: all parameters are 1.</summary>
    LorentzBerthelot,

    /// <summary>
    /// The reducing temperature is shifted from the linear one by an amount that follows from the critical points and the acentric
    /// factors. The reducing molar volume is linear. Made for refrigerants by E. W. Lemmon and M. O. McLinden, Thermophysical
    /// Properties and Transfer Processes of New Refrigerants, Paderborn 2001, and printed as eq. (4) in
    /// https://tsapps.nist.gov/publication/get_pdf.cfm?pub_id=831869.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The best rule for a hydrocarbon with a refrigerant: the reducing temperature differs by 1.7 % on average from the fitted one,
    /// against 3.6 % with <see cref="Linear"/>. For two refrigerants it is 0.9 % against 1.5 %. With carbon dioxide both are the same,
    /// and for two hydrocarbons and all other fluids <see cref="Linear"/> is better.
    /// </para>
    /// <para>
    /// The rule needs the dipole moments of both fluids to decide which is the first one. It is refused if one is not known, for
    /// example that of R218, R227EA or R1233zd(E), if both are the same, and if the fluids are too different, for example methane
    /// or nitrogen with most refrigerants. It is not good for R1132a with R32: the bubble temperatures of R468A, B and C are 1 K to 3 K below those
    /// of ASHRAE, and with <see cref="Linear"/> 2 K to 3 K above them.
    /// </para>
    /// </remarks>
    LemmonMcLinden,
}
